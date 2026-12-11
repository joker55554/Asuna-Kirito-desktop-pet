param([string]$ProgramPath = (Join-Path (Split-Path $PSScriptRoot) '桐人和亚丝娜.exe'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path $ProgramPath))
$flags=[Reflection.BindingFlags]'Instance, NonPublic, Public'
$wardrobe=$assembly.GetType('AincradDesktop.Wardrobe').GetMethod('For',[Reflection.BindingFlags]'NonPublic,Static')
$art=$assembly.GetType('AincradDesktop.PetArt')
$pose=$assembly.GetType('AincradDesktop.Pose')
$dst=New-Item -ItemType Directory -Force (Join-Path (Split-Path $PSScriptRoot) 'desktop/assets')
foreach($boy in @($true,$false)){
 foreach($o in $wardrobe.Invoke($null,@($boy))){
  $id=$o.GetType().GetField('Id',$flags).GetValue($o)
  $sprites=$art.GetConstructors($flags)[0].Invoke(@($o))
  $visual=[Windows.Media.DrawingVisual]::new()
  $dc=$visual.RenderOpen()
  $i=0
  foreach($frame in @('Idle,0,0','Idle,0,1','Idle,0,2','Walk,0,0','Walk,.17,0','Walk,.33,0','Wave,0,0','Wave,.21,0','Sit,0,0')){
   $s=$frame.Split(',')
   $img=$art.GetMethod('Select',$flags).Invoke($sprites,@([Enum]::Parse($pose,$s[0]),[double]::Parse($s[1],[Globalization.CultureInfo]::InvariantCulture),[int]$s[2]))
   $dc.DrawImage($img,[Windows.Rect]::new(($i%3)*336,[math]::Floor($i/3)*400,336,400))
   $i++
  }
  $dc.Close()
  $sheet=[Windows.Media.Imaging.RenderTargetBitmap]::new(1008,1200,96,96,[Windows.Media.PixelFormats]::Pbgra32)
  $sheet.Render($visual)
  $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
  $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($sheet))
  $file=[IO.File]::Create([IO.Path]::Combine($dst.FullName,"$id.png"))
  try {$enc.Save($file)} finally {$file.Dispose()}
 }
}
