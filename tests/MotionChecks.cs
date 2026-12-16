using System;
using System.Collections;
using System.Reflection;

namespace MidwayAtlas {
    // Standalone checks. Compile together with ShuffleEngine.cs, not with the app.
    static class MotionChecks {
        const BindingFlags Instance=BindingFlags.NonPublic | BindingFlags.Instance;
        static int count;
        static void Check(string name,int strong,int weak,double path,double flash,
                          int duration,bool recover,bool equal,bool expected,double x=.02,double y=.02,
                          bool trust=true,bool obscureSide=false) {
            var e=new ShuffleEngine(852,480);
            var t=typeof(ShuffleEngine);
            var ft=t.GetNestedType("PathFrame",BindingFlags.NonPublic);
            var history=(IList)t.GetField("motion",Instance).GetValue(e);
            var seats=(double[])t.GetField("seat",Instance).GetValue(e);
            for(int i=0;i<24;i++) {
                seats[i]=.84;
                e.Prizes[i]=(i%2==0||equal)?Prize.Gold:Prize.Other;
            }
            for(int a=0;a<10;a++) {
                var frame=Activator.CreateInstance(ft,true);
                ft.GetField("Time",Instance).SetValue(frame,(long)(100+33*a));
                var response=(double[])ft.GetField("Response",Instance).GetValue(frame);
                for(int i=0;i<24;i++)response[i*40]=.84;
                for(int p=0;p<strong+weak;p++) {
                    int i=2*p,j=i+1;
                    bool known=p<strong,empty=a<(known?8:duration);
                    double intensity=known?.8:path;
                    if(empty){
                        response[i*40]=known?.02:x;
                        response[j*40]=known?.02:y;
                    }
                    if(!known && !recover)seats[i]=seats[j]=.04;
                    for(int k=0;k<5;k++) {
                        double val=empty?intensity:0;
                        if(k==4 && !known)val=empty?flash:0;
                        if(obscureSide && k==2 && !known)val=intensity;
                        response[i*40+5+k]=val;
                    }
                }
                history.Add(frame);
            }
            bool actual=(bool)t.GetMethod("Resolve",Instance).Invoke(e,null);
            if(actual!=expected)throw new Exception(name+" expected="+expected+" actual="+actual);
            if(actual && weak==1 && (e.LastPairs[2*strong]!=2*strong+1 ||
                 e.Prizes[2*strong+1]!=(trust?Prize.Gold:Prize.Unknown)))throw new Exception(name+" swap confidence");
            count++;
            Console.WriteLine("PASS "+name);
        }
        public static void Main() {
            Check("ten normal",10,0,0,0,0,true,false,true);
            Check("single weak but coherent pair",9,1,.12,.18,5,true,false,true);
            Check("same reward and weak pulse",9,1,.1,.05,5,true,true,true);
            Check("different rewards need stronger pulse",9,1,.1,.05,5,true,false,false);
            Check("no motion",0,0,0,0,0,true,false,false);
            Check("nine only",9,0,0,0,0,true,false,false);
            Check("eleven pairs",11,0,0,0,0,true,false,false);
            Check("two missing pairs",8,2,.10,.20,4,true,false,false);
            Check("conflicting weak candidates",9,2,.12,.20,4,true,false,false);
            Check("same reward but no path",9,1,0,0,5,true,true,false);
            Check("static background",9,1,.15,0,5,true,false,false);
            Check("vacancy with no return",9,1,.15,.19,5,false,false,false);
            Check("only one vacant frame",9,1,.12,.22,1,true,false,false);
            Check("partial overlay, strong transient",9,1,.30,.21,5,true,false,true,.02,.50);
            Check("partial overlay, weak transient",9,1,.30,.09,5,true,false,false,.02,.50);
            Check("partial overlay, one unmoving",9,1,.30,.21,5,true,false,false,.02,.64);
            Check("partial overlay, neither cleared",9,1,.30,.21,5,true,false,false,.18,.50);
            Check("partial overlay, weak path",9,1,.15,.21,5,true,false,false,.02,.50);
            Check("covered midpoint, two clear approaches",9,1,.61,0,5,true,false,true);
            Check("covered midpoint, poor return",9,1,.61,0,5,false,false,true,trust:false);
            Check("covered midpoint, only one approach",9,1,.61,0,5,true,false,true,trust:false,obscureSide:true);
            Check("covered midpoint, no selected pair",9,1,.50,0,5,true,false,false);
            Console.WriteLine(count+" motion checks passed");
        }
    }
}
