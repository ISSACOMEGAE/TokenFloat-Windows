// Recreate the upstream gauge mark in Windows icon format.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
class Gauge {
 static void Main(){
    int[] sizes={16,24,32,48,64,128,256};
    var images=new List<byte[]>();
    foreach(int n in sizes)using(var b=new Bitmap(n,n))using(var g=Graphics.FromImage(b)){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/100f,n/100f);
        using(var fill=new LinearGradientBrush(new Point(23,0),new Point(70,98),Color.FromArgb(34,100,88),Color.FromArgb(7,26,28)))
            g.FillEllipse(fill,2,2,96,96);
        using(var pen=new Pen(Color.FromArgb(112,187,164),1.6f)){
            g.DrawEllipse(pen,3,3,94,94);
            pen.StartCap=pen.EndCap=LineCap.Round;pen.Width=n<=24?7:5;
            pen.Color=Color.FromArgb(55,109,100);g.DrawArc(pen,20,20,60,60,144,252);
            pen.Color=Color.FromArgb(115,250,199);g.DrawArc(pen,20,20,60,60,144,167.4f);
            pen.Color=Color.White;pen.Width=n<=24?6:3.8f;
            g.DrawLine(pen,50,50,64,34);g.FillEllipse(Brushes.White,44,44,12,12);
        }
        using(var m=new MemoryStream())using(var v=new BinaryWriter(m)){
            v.Write(40);v.Write(n);v.Write(n*2);v.Write((short)1);v.Write((short)32);
            v.Write(0);v.Write(n*n*4);v.Write(new byte[16]);
            for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++)v.Write(b.GetPixel(x,y).ToArgb());
            v.Write(new byte[(n+31)/32*4*n]);
            images.Add(m.ToArray());
        }
    }
    using(var f=new BinaryWriter(File.Create("assets/Meter.ico"))){
        f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);int pos=6+sizes.Length*16;
        for(int j=0;j<sizes.Length;j++){int n=sizes[j];
            f.Write((byte)n);f.Write((byte)n);f.Write((short)0);f.Write((short)1);f.Write((short)32);
            f.Write(images[j].Length);f.Write(pos);pos+=images[j].Length;
        }
        foreach(var b in images)f.Write(b);
    }
 }
}