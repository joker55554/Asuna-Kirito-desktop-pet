using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;

namespace AincradDesktop
{
    // One continuous textured surface keeps hair, skin and clothes joined at their edges.
    internal sealed class ParallaxPortrait : Viewport3D
    {
        private const int Columns=20, Rows=24;
        private const double WidthUnits=840, HeightUnits=1000;
        private readonly bool kirito;
        private readonly Dictionary<ImageSource,Material> ink=new Dictionary<ImageSource,Material>();
        private readonly MeshGeometry3D mesh=new MeshGeometry3D();
        private readonly GeometryModel3D figure;
        private readonly ScaleTransform mirror=new ScaleTransform(1,1);
        private readonly Weight[][] weights=new Weight[2][];
        private Outfit outfit;
        private PetArt art;
        private double targetX,targetY,lookX,lookY,previousTime;
        private Pose pose=Pose.Idle;
        private int blink;
        private double age;
        internal bool FollowPointer=true;

        private struct Weight
        {
            internal double X,Y,Depth,Hair,Hem,Chest,Anchor;
        }

        internal ParallaxPortrait(bool boy)
        {
            kirito=boy;
            ClipToBounds=true;
            IsHitTestVisible=false;
            RenderTransformOrigin=new Point(.5,.5);
            RenderTransform=mirror;
            Camera=new OrthographicCamera(new Point3D(0,0,1700),new Vector3D(0,0,-1),new Vector3D(0,1,0),WidthUnits);
            weights[0]=BuildWeights(false);weights[1]=BuildWeights(true);
            for(int row=0;row<=Rows;row++)for(int col=0;col<=Columns;col++)
            {
                int i=row*(Columns+1)+col;
                var w=weights[0][i];
                mesh.Positions.Add(new Point3D(w.X,w.Y,w.Depth*40));
                mesh.TextureCoordinates.Add(new Point((double)col/Columns,(double)row/Rows));
                mesh.Normals.Add(new Vector3D(0,0,1));
                if(row==0 || col==0)continue;
                int topLeft=i-Columns-2;
                Triangle(topLeft,i-1,i);Triangle(topLeft,i,i-Columns-1);
            }
            mesh.TriangleIndices.Freeze();mesh.TextureCoordinates.Freeze();mesh.Normals.Freeze();
            figure=new GeometryModel3D{Geometry=mesh};
            Children.Add(new ModelVisual3D{Content=new AmbientLight(Colors.White)});
            Children.Add(new ModelVisual3D{Content=figure});
        }

        private void Triangle(int a,int b,int c)
        {mesh.TriangleIndices.Add(a);mesh.TriangleIndices.Add(b);mesh.TriangleIndices.Add(c);}
        private static double Ease(double lo,double hi,double x)
        {double t=Math.Max(0,Math.Min(1,(x-lo)/(hi-lo)));return t*t*(3-2*t);}

        private Weight[] BuildWeights(bool seated)
        {
            var result=new Weight[(Rows+1)*(Columns+1)];
            double top=seated?(kirito?.37:.32):.015;
            for(int row=0;row<=Rows;row++)for(int col=0;col<=Columns;col++)
            {
                double u=(double)col/Columns,v=(double)row/Rows;
                double y=(v-top)/(1-top),side=Math.Abs(u-.5);
                double core=1-Ease(.10,.36,side);
                double head=(1-Ease(.15,.28,y))*(1-Ease(.105,.23,side));
                double torso=core*Ease(.13,.29,y)*(1-Ease(.53,.82,y));
                double hair=Ease(.07,.18,side)*(1-Ease(.30,.45,side))*
                    Ease(.04,.17,y)*(1-Ease(kirito?.20:.43,kirito?.33:.70,y));
                double hem=Ease(.13,.27,side)*Ease(.42,.62,y)*(1-Ease(.81,.99,y));
                double anchor=1-Ease(.78,.985,y);
                double xPosition=(u-.5)*WidthUnits, yPosition=(.5-v)*HeightUnits;
                result[row*(Columns+1)+col]=new Weight{
                    X=xPosition,Y=yPosition,
                    Depth=(.30+head*.74+torso*.47-hair*.34-hem*.54)*anchor,
                    Hair=hair,Hem=hem,Chest=torso,Anchor=anchor};
            }
            return result;
        }

        internal void Wear(Outfit selected)
        {
            if(selected==outfit) return;
            var next=new PetArt(selected);
            ink.Clear();
            outfit=selected;
            art=next;
            SetFrame(art.Select(pose,age,blink));
        }

        private void SetFrame(ImageSource source)
        {
            Material material;
            if(!ink.TryGetValue(source,out material))
            {
                // Rasterize the registered art once. The mesh can then deform it without rerasterizing the drawing.
                var visual=new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                using(var dc=visual.RenderOpen())dc.DrawImage(source,new Rect(0,0,672,800));
                var bitmap=new RenderTargetBitmap(672,800,96,96,PixelFormats.Pbgra32);
                bitmap.Render(visual);bitmap.Freeze();
                var brush=new ImageBrush(bitmap){Stretch=Stretch.Fill};
                material=new DiffuseMaterial(brush);material.Freeze();ink.Add(source,material);
            }
            if(figure.Material!=material)figure.Material=material;
        }

        internal void Look(double x,double y)
        {
            targetX=Math.Max(-1,Math.Min(1,x));targetY=Math.Max(-1,Math.Min(1,y));
        }

        internal void Animate(Pose current,bool right,double elapsed,int eyelid,double time)
        {
            pose=current;age=elapsed;blink=eyelid;
            SetFrame(art.Select(pose,age,blink));
            double dt=Math.Max(0,Math.Min(.14,time-previousTime));previousTime=time;
            double follow=1-Math.Exp(-dt*9);
            lookX+=((FollowPointer?targetX:0)-lookX)*follow;
            lookY+=((FollowPointer?targetY:0)-lookY)*follow;
            double sign=outfit.FacesRight==right?1:-1;
            mirror.ScaleX=sign;
            double breathing=Math.Sin(time*(kirito?1.64:1.82)+(kirito?0:1.1));
            double stride=pose==Pose.Walk?Math.Sin(age*Math.PI/.32):0;
            double breeze=Math.Sin(time*1.45+(kirito?.7:2.4));
            var points=new Point3DCollection((Columns+1)*(Rows+1));
            foreach(var w in weights[pose==Pose.Sit?1:0])
            {
                // Face and chest respond first, locks and long coat panels trail behind. Soles stay planted.
                double x=w.X+sign*lookX*(20*w.Depth-4*w.Hem)+breeze*(5*w.Hair+4*w.Hem)+stride*(7*w.Hem-2*w.Chest);
                double y=w.Y+lookY*(10*w.Depth-2*w.Hem)+breathing*(2.4*w.Anchor+2.7*w.Chest)
                    +Math.Abs(stride)*3*w.Anchor;
                points.Add(new Point3D(x,y,w.Depth*40));
            }
            points.Freeze();mesh.Positions=points;
        }
    }
}
