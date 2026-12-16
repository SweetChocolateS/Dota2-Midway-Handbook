using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MidwayAtlas {
    // Procedurally rendered calibration sequence, independent of the live session.
    // Only the rendered pixel buffer goes into the classifier.
    internal sealed class ShuffleDemo {
        internal const int End=246;
        internal const int Width=852,Height=480;
        internal readonly ShuffleEngine Engine=new ShuffleEngine(Width,Height);
        internal readonly Prize[] Expected=new Prize[24];
        readonly Prize[] initial=new Prize[24];
        readonly int[,] moves=new int[7,24];
        readonly byte[] pixels=new byte[Width*Height*4];
        readonly DrawingVisual scene=new DrawingVisual();
        internal readonly RenderTargetBitmap Bitmap=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
        static readonly double[] XStep={74,83,93,107},YLine={60,112,177,261};
        static readonly double[] Px={70,78,88,99},Py={80,131,194,274};
        static readonly Brush Copper=new SolidColorBrush(Color.FromRgb(173,132,92));
        static readonly Brush Edge=new SolidColorBrush(Color.FromRgb(225,195,160));
        static readonly Brush Dark=new SolidColorBrush(Color.FromRgb(16,23,30));
        static readonly Brush Side=new SolidColorBrush(Color.FromRgb(80,53,43));
        static readonly Brush Coin=new SolidColorBrush(Color.FromRgb(250,192,50));
        static readonly Brush Life=new SolidColorBrush(Color.FromRgb(224,54,77));
        static readonly Pen Guide=new Pen(new SolidColorBrush(Color.FromRgb(41,58,70)),1.4);
        static readonly Pen Rim=new Pen(Edge,1.6);
        static readonly Geometry Heart=Geometry.Parse("M0 10 C-26 -5 -10 -18 0 -9 C10 -18 26 -5 0 10 Z");

        internal ShuffleDemo(int seed) {
            var rng=new Random(seed);
            for(int i=0;i<24;i++)initial[i]=i==12?Prize.Life:i<12?Prize.Gold:Prize.Other;
            for(int i=23;i>0;i--) {
                int j=rng.Next(i+1);Prize t=initial[i];initial[i]=initial[j];initial[j]=t;
            }
            Array.Copy(initial,Expected,24);
            for(int s=0;s<7;s++) {
                int pairs=0;
                do {
                    for(int i=0;i<24;i++)moves[s,i]=i;
                    pairs=0;
                    for(int attempt=0;attempt<420 && pairs<10;attempt++) {
                        int a=rng.Next(24),b=a+rng.Next(-1,2)+6*rng.Next(-1,2);
                        if(b<0||b>=24||a==b||Math.Abs(a%6-b%6)>1||moves[s,a]!=a||moves[s,b]!=b)continue;
                        moves[s,a]=b;moves[s,b]=a;pairs++;
                    }
                }while(pairs<10);
                for(int i=0;i<24;i++)if(i<moves[s,i]) {
                    int j=moves[s,i];Prize v=Expected[i];Expected[i]=Expected[j];Expected[j]=v;
                }
            }
        }
        static Point Center(int i){return new Point(426+(i%6-2.5)*XStep[i/6],YLine[i/6]);}
        internal void Paint(int f,bool analyze) {
            using(var dc=scene.RenderOpen()) {
                dc.DrawRectangle(Dark,null,new Rect(0,0,Width,Height));
                for(int i=0;i<24;i++) {
                    var a=Center(i);
                    if(i%6!=5)dc.DrawLine(Guide,a,Center(i+1));
                    if(i<18)dc.DrawLine(Guide,a,Center(i+6));
                    dc.DrawEllipse(Dark,Guide,a,6,5);
                }
                for(int i=0;i<24;i++) {
                    if(f<36) {
                        var p=new Point(426+(i%6-2.5)*Px[i/6],Py[i/6]);
                        double r=Px[i/6]*.077;
                        if(initial[i]==Prize.Life) {
                            dc.PushTransform(new TranslateTransform(p.X,p.Y));
                            dc.PushTransform(new ScaleTransform(.78,.78));dc.DrawGeometry(Life,null,Heart);
                            dc.Pop();dc.Pop();
                        } else if(initial[i]==Prize.Gold) {
                            dc.DrawEllipse(Coin,new Pen(Brushes.LightYellow,1),p,r,r);
                            dc.DrawEllipse(null,new Pen(Brushes.Orange,1.5),p,r*.62,r*.62);
                        } else dc.DrawEllipse(Brushes.SlateGray,Guide,p,r*.68,r*.68);
                        continue;
                    }
                    Point at=Center(i);
                    int t=f-51,s=t/24;
                    if(t>=0 && s<7 && t%24<15) {
                        Point to=Center(moves[s,i]);double u=(t%24)/15.0;
                        at+=u*(to-at);
                    }
                    double w=XStep[i/6]*.345,h=w*.65;
                    dc.DrawRoundedRectangle(Side,Rim,new Rect(at.X-w/2,at.Y-h/2+6,w,h+5),3,3);
                    dc.DrawRoundedRectangle(Copper,Rim,new Rect(at.X-w/2,at.Y-h/2,w,h),3,3);
                    dc.DrawRoundedRectangle(Edge,null,new Rect(at.X-3,at.Y+h/2-1,6,6),1,1);
                }
            }
            Bitmap.Render(scene);
            if(analyze) {
                Bitmap.CopyPixels(pixels,Width*4,0);
                Engine.Feed(pixels,(long)f*1000/30);
            }
        }
    }
}
