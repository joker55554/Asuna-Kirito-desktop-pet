using System;
using System.IO;

namespace AincradDesktop
{
    internal sealed class Outfit
    {
        internal readonly string Id, Label;
        internal readonly bool FacesRight;
        internal Outfit(string id, string label, bool facesRight)
        { Id=id; Label=label; FacesRight=facesRight; }
    }

    internal static class Wardrobe
    {
        private static readonly Outfit[] Kirito = {
            new Outfit("k-sao", "SAO · 黑色长衣", true),
            new Outfit("k-alo", "ALO · 影精灵", true),
            new Outfit("k-academy", "修剑学院 · 上级修剑士制服", false),
            new Outfit("k-ggo", "GGO · 幽灵子弹", false)
        };
        private static readonly Outfit[] Asuna = {
            new Outfit("a-sao", "SAO · 血盟骑士团", false),
            new Outfit("a-alo", "ALO · 水精灵", false),
            new Outfit("a-stacia", "Underworld · 创世神史提西亚", false),
            new Outfit("a-casual", "现实世界 · 结城明日奈私服", false)
        };
        internal static Outfit[] For(bool kirito) { return kirito ? Kirito : Asuna; }
        internal static string Location(bool kirito)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AincradDesktopPets", kirito ? "kirito.outfit" : "asuna.outfit");
        }
        internal static Outfit Read(string path, bool kirito)
        {
            Outfit[] choices=For(kirito);
            try
            {
                if(File.Exists(path))
                {
                    string id=File.ReadAllText(path).Trim();
                    if(id=="ALO") return choices[1];
                    foreach(Outfit choice in choices) if(choice.Id==id) return choice;
                }
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
            return choices[0];
        }
        internal static void Save(string path,Outfit outfit)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string draft=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(draft,outfit.Id);
                if(File.Exists(path)) File.Replace(draft,path,null); else File.Move(draft,path);
            }
            finally {if(File.Exists(draft))File.Delete(draft);}
        }
    }
}
