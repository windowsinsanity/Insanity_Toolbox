#requires -PSEdition Desktop
param(
 [Parameter(Mandatory)][string]$GifPath,
 [Parameter(Mandatory)][string]$IconPath
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if(-not ('InsanityIconWriter' -as [type])){
 Add-Type -ReferencedAssemblies 'System.Drawing.dll' -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class InsanityIconWriter {
 public static void Write(string gifPath, string iconPath) {
  using (var source = Image.FromFile(gifPath)) {
   source.SelectActiveFrame(FrameDimension.Time, 0);
   using (var frame = new Bitmap(source)) {
    int left=frame.Width, top=frame.Height, right=0, bottom=0;
    for (int y=0; y<frame.Height; y++) {
     for (int x=0; x<frame.Width; x++) {
      if (frame.GetPixel(x,y).A==0) continue;
      left=Math.Min(left,x); top=Math.Min(top,y);
      right=Math.Max(right,x+1); bottom=Math.Max(bottom,y+1);
     }
    }
    if (left>=right||top>=bottom) throw new InvalidDataException("The logo frame is empty.");
    var art=Rectangle.FromLTRB(left,top,right,bottom);
    int[] sizes={16,20,24,32,40,48,64,96,128,256};
    var data=new byte[sizes.Length][];
    for (int i=0; i<sizes.Length; i++) data[i]=IconFrame(frame,art,sizes[i]);
    using (var writer=new BinaryWriter(File.Open(iconPath,FileMode.Create))) {
     writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
     int offset=6+16*sizes.Length;
     for(int i=0;i<sizes.Length;i++) {
      byte side=(byte)(sizes[i]==256?0:sizes[i]);
      writer.Write(side);writer.Write(side);writer.Write((byte)0);writer.Write((byte)0);
      writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(data[i].Length);writer.Write(offset);
      offset+=data[i].Length;
     }
     foreach(var entry in data) writer.Write(entry);
    }
   }
  }
 }

 static byte[] IconFrame(Bitmap source,Rectangle art,int size) {
  using(var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb))
  using(var bytes=new MemoryStream()) {
   using(var graphics=Graphics.FromImage(bitmap)) {
    graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
    graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
    graphics.CompositingMode=CompositingMode.SourceCopy;
    double scale=(size-2*Math.Max(1,Math.Round(size*.055)))/Math.Max(art.Width,art.Height);
    int w=(int)Math.Round(art.Width*scale),h=(int)Math.Round(art.Height*scale);
    graphics.DrawImage(source,new Rectangle((size-w)/2,(size-h)/2,w,h),art,GraphicsUnit.Pixel);
   }
   if(size==256) bitmap.Save(bytes,ImageFormat.Png);
   else using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true)) {
    int maskRow=((size+31)/32)*4;
    writer.Write(40);writer.Write(size);writer.Write(size*2);
    writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(0);
    writer.Write(size*size*4+maskRow*size);
    for(int j=0;j<4;j++) writer.Write(0);
    for(int y=size-1;y>=0;y--) for(int x=0;x<size;x++) {
     var pixel=bitmap.GetPixel(x,y);
     writer.Write(pixel.B);writer.Write(pixel.G);writer.Write(pixel.R);writer.Write(pixel.A);
    }
    for(int y=size-1;y>=0;y--) {
     var mask=new byte[maskRow];
     for(int x=0;x<size;x++) if(bitmap.GetPixel(x,y).A==0) mask[x/8]|=(byte)(128>>(x%8));
     writer.Write(mask);
    }
   }
   return bytes.ToArray();
  }
 }
}
'@
}
[InsanityIconWriter]::Write((Resolve-Path -LiteralPath $GifPath).Path,$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($IconPath))
