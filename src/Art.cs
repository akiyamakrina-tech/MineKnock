using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
namespace Redstone {
internal static class Art {
    static Dictionary<string, SolidColorBrush> palette = new Dictionary<string, SolidColorBrush>();
    public static SolidColorBrush B(string rgb) {
        SolidColorBrush b;
        if(!palette.TryGetValue(rgb,out b)) {
            b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+rgb));
            b.Freeze();palette[rgb]=b;
        }
        return b;
    }
    public static LinearGradientBrush Grad(string a,string b,double deg=0){
        var r=new LinearGradientBrush(B(a).Color,B(b).Color,deg);r.Freeze();return r;
    }
    static Brush Halo(string color,byte a) {
        Color c=B(color).Color; c.A=a;
        Color d=c;d.A=0;
        var r=new RadialGradientBrush(c,d);r.Freeze();return r;
    }
    static void Poly(DrawingContext d,Brush b, params double[] xy){
        var geo=new StreamGeometry();
        using(var ctx=geo.Open()) {
            ctx.BeginFigure(new Point(xy[0],xy[1]),true,true);
            for(int i=2;i<xy.Length;i+=2)ctx.LineTo(new Point(xy[i],xy[i+1]),true,false);
        }
        geo.Freeze();d.DrawGeometry(b,null,geo);
    }
    static void RectF(DrawingContext d,Brush b,double x,double y,double w,double h) {
        d.DrawRectangle(b,null,new Rect(x,y,w,h));
    }
    static void Dot(DrawingContext d,Brush b,double x,double y,double w,double h) {
        d.DrawEllipse(b,null,new Point(x,y),w,h);
    }
    static ImageSource Draw(int w,int h,Action<DrawingContext> a) {
        var g=new DrawingGroup();using(var d=g.Open()){
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            RectF(d,Brushes.Transparent,0,0,w,h);a(d);d.Pop();
        }g.Freeze();var image=new DrawingImage(g);image.Freeze();return image;
    }
    public static Image Image(ImageSource s,double w,double h){
        return new Image{Source=s,Width=w,Height=h,Stretch=Stretch.Fill,IsHitTestVisible=false};
    }
    public static ImageSource Mark(){
        return Draw(36,36,delegate(DrawingContext d){
            Poly(d,B("8DFDE7"),18,1,34,9,18,17,2,9);
            Poly(d,B("43DCC1"),2,11.6,17,19.2,17,35,2,27.2);
            Poly(d,B("239C9F"),19,19.2,34,11.6,34,27.2,19,35);
            Poly(d,B("113438"),17.8,6,23.8,9,17.8,12,11.8,9);
            Poly(d,B("113438"),7.4,18.3,11.8,20.5,11.8,25.5,7.4,23.3);
            Poly(d,B("113438"),24,20.5,28.4,18.3,28.4,23.3,24,25.5);
        });
    }
    static void Cube(DrawingContext d,double x,double y,double w,double h,string top,string left,string right){
        double e=w*.5;
        Poly(d,B(left),x-w,y,x,y+e,x,y+e+h,x-w,y+h);
        Poly(d,B(right),x,y+e,x+w,y,x+w,y+h,x,y+e+h);
        Poly(d,B(top),x,y-e,x+w,y,x,y+e,x-w,y);
    }
    static void Tree(DrawingContext d,double x,double y,double k,bool lit){
        d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(k,k));
        Cube(d,0,-12,4,14,"836052","633D34","3A2A31");
        for(int j=0;j<4;j++){
            double w=18-j*3.3;
            Cube(d,0,-19-9*j,w,9,lit?(j%2==0?"349F7B":"56BF80"):(j%2==1?"319894":"257D87"),
                 lit?"25846D":"155972",lit?"175557":"123F5E");
            if(j<3)RectF(d,B("9543D2A5"),-w+3,-17-9*j,2,3);
        }
        Cube(d,0,-56,4.7,7,lit?"91D984":"5ED9BA","329C88","206776");d.Pop();d.Pop();
    }
    static void Island(DrawingContext d,double x,double y,double k,int seed){
        var r=new Random(seed);
        d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(k,k));
        int[] rows={3,3,4,4,4,4,3,3,2};
        var stones=new[]{"1D3F59","294562","243550","374C6B","253953","1F2A47"};
        for(int sum=-8;sum<=8;sum++)for(int a=-4;a<=4;a++){
            int b=sum-a;if(Math.Abs(b)>rows[a+4]||Math.Abs(a)>rows[b+4])continue;
            int depth=Math.Max(1,5-(int)Math.Sqrt(a*a+b*b)+r.Next(0,2));
            double u=(a-b)*11,v=(a+b)*5.5;
            for(int j=depth;j>0;j--)Cube(d,u,v+11*j,11.12,11.2,"1D3951",stones[r.Next(stones.Length)],j%3==1?"15233E":"1A2946");
            Cube(d,u,v+3,11.12,10,"624C3D",r.Next(2)==0?"78543B":"614332","493442");
            Cube(d,u,v,11.16,r.Next(3,7),r.Next(4)==0?"71CD80":r.Next(3)==0?"49B886":"57C57D",r.Next(2)==0?"269776":"23836A","19665D");
            if((Math.Abs(b)>2||Math.Abs(a)>2)&&r.Next(3)==1){
                for(int j=0;j<3;j++)RectF(d,B(j==2?"A6EE84":"22835A"),u-3+3*j,v-4-r.Next(3),1.6,6);
            }
        }
        for(int j=0;j<7;j++){
            double u=r.Next(-85,85), v=r.Next(56,92);
            Cube(d,u,v,2+r.Next(3),4,"37546C","233D56","17243E");
        }
        d.Pop();d.Pop();
    }
    static void Cabin(DrawingContext d,double x,double y){
        d.PushTransform(new TranslateTransform(x,y));
        // Walls and pitched gables in a 2:1 isometric projection.
        Cube(d,0,-3,36,4,"AB8465","755D53","564751");
        Cube(d,0,-34,32,31,"CC8B52","BF7240","714438");
        for(int j=0;j<5;j++){
            double v=-34+6*j;
            Poly(d,B("854D35"),-32,v,0,v+16,0,v+17,-32,v+1);
            Poly(d,B("563334"),0,v+16,32,v,32,v+1,0,v+17);
        }
        Poly(d,B("E9A958"),-32,-34,-16,-64,0,-18);
        for(int j=0;j<3;j++){
            double u=-31+j*15.2;
            Cube(d,u,-34+(u+32)*.5,2.7,31,"FFCE82","744132","4B2E2D");
        }
        Poly(d,B("4A2F31"),-14,-1-26,-4,-22,-4,-5,-14,-10);
        Poly(d,B("9F5931"),-13,-25,-5,-21,-5,-5.5,-13,-9.5);
        RectF(d,B("FFE18F"),-12,-16,2,2);
        for(int j=0;j<3;j++){
            double u=j==0?-28:5+14*(j-1),v=j==0?-26:-14.5-u*.5, v2=j==0?v+4.5:v-4.5;
            Poly(d,B("57342F"),u-1,v-2,u+10,v2-2,u+10,v2+11,u-1,v+11);
            Poly(d,B("FFD270"),u,v,u+9,v2,u+9,v2+9,u,v+9);
            RectF(d,B("995025"),u+4,v+(v2-v)*.5-1,1,11);
            Dot(d,Halo("FFB030",93),u+4.5,(v+v2)*.5+4.5,14,14);
        }
        // Overhanging roof with a brick chimney and a light ridge.
        Poly(d,B("55333B"),-39,-36,-18,-70,4,-15,4,-10,-18,-62,-39,-29);
        Poly(d,B("E9894C"),-39,-36,-18,-70,21,-89,0,-55);
        Poly(d,B("7B383B"),-18,-70,21,-89,42,-34,4,-15);
        for(int j=0;j<6;j++){
            double u=4-3.65*j,v=-15-j*9.15;
            Poly(d,B(j%2==0?"BE4E40":"D55C40"),u,v,u+39,v-19.5,u+35,v-29.3,u-4,v-9.8);
            Poly(d,B("FF9754"),u,v,u+39,v-19.5,u+39,v-21,u,v-1.5);
            Poly(d,B("783134"),u,v,u-4,v-9.8,u-4,v-6.5,u,v+3.3);
        }
        Poly(d,B("FFB85F"),-19,-70,20,-89,24,-86,-15,-66);
        Cube(d,17,-92,6,18,"9BA3AF","56667D","394258");
        Cube(d,17,-95,7,4,"B4C4CD","7988A1","525976");
        Cube(d,17,-95.5,4,1,"303A51","303A51","303A51");
        Poly(d,B("774233"),-20,-45,-12,-41,-12,-33,-20,-37);
        Poly(d,B("FFE891"),-19,-43,-13,-40,-13,-35,-19,-38);
        Dot(d,Halo("FFBB38",142),-16,-39,12,12);
        for(int j=0;j<3;j++)Cube(d,-9-j*5,-9+j*3,6,3,"DBAD73","926648","704034");
        d.Pop();
    }
    static void Lamp(DrawingContext d,double x,double y,double size) {
        Cube(d,x,y-10*size,2.1*size,11*size,"DBB880","6B4F40","4B3A3C");
        Cube(d,x,y-15*size,4*size,6*size,"FFFFA7","FFE982","FFAB44");
        Cube(d,x,y-16*size,4.4*size,2*size,"BE815A","7F483D","524359");
        Dot(d,Halo("FFB840",165),x,y-12*size,15*size,15*size);
    }
    public static ImageSource Sky() {
        return Draw(900,210,delegate(DrawingContext d){
            RectF(d,Grad("122B37","173269",-8),0,0,900,210);
            Dot(d,Halo("3484CA",184),665,125,338,200);
            Dot(d,Halo("26CFC4",114),501,126,280,151);
            var r=new Random(27);
            for(int j=0;j<97;j++){
                double x=r.Next(290,900), y=r.Next(0,153),s=r.NextDouble()*1.45+.4;
                RectF(d,B(j%2==0?"9CCBE6FF":"7784FCE8"),x,y,s,s);
                if(j%12==0){RectF(d,B("87EDFFFD"),x-2,y,6,1);RectF(d,B("87EDFFFD"),x,y-2,1,6);}
            }
            Dot(d,Halo("C4F8FF",122),789,46,74,74);
            Dot(d,B("DEF8FF"),789,46,20,20);
            for(int layer=0;layer<3;layer++){
                for(int x=200;x<910;x+=11){
                    double z=101+layer*32+Math.Sin(x*.017+layer*1.7)*24+Math.Cos(x*.046+layer*2.6)*17+r.Next(-5,5);
                    RectF(d,B(new[]{"643C88AC","7331688E","A0184066"}[layer]),x,z,11.5,220-z+18);
                }
            }
            for(int j=0;j<8;j++){
                int x=r.Next(342,890),y=r.Next(26,122);
                RectF(d,B("286BE7FD"),x,y,45,4); RectF(d,B("356BE7FD"),x+9,y-4,23,5);
                RectF(d,B("248CCFEA"),x+44,y+7,19,3);
            }
            var fg=new LinearGradientBrush();
            fg.StartPoint=new Point(0,0);fg.EndPoint=new Point(1,0);
            fg.GradientStops.Add(new GradientStop(B("102A36").Color,0));
            fg.GradientStops.Add(new GradientStop(B("E8112836").Color,.295));
            fg.GradientStops.Add(new GradientStop(B("00112836").Color,.59));
            RectF(d,fg,0,0,900,210);
        });
    }
    public static ImageSource Home(){
        return Draw(240,226,delegate(DrawingContext d) {
            Island(d,118,128,1.12,11);
            Tree(d,81,109,1.12,false);Tree(d,54,122,.9,true);
            Tree(d,164,112,1.33,true);Tree(d,187,128,.83,false);
            Cabin(d,117,132);
            Tree(d,65,141,.58,false);Tree(d,169,143,.56,true);
            Lamp(d,139,154,1.1);Lamp(d,81,149,.87);
            for(int j=0;j<4;j++)Cube(d,106-j*4,135+j*4,4.5,2,"F1CB85","A67C54","694444");
            for(int j=0;j<8;j++) {int x=125+j*3,y=145-j%3;
                RectF(d,B("167D5F"),x,y-3,1,5);RectF(d,B(j%2==0?"FFB144":"FFF9C4"),x-1,y-5,3,3);}
        });
    }
    public static ImageSource Satellite(bool right){
        return Draw(124,127,delegate(DrawingContext d){
            Island(d,62,76,.6,right?7:3);
            Tree(d,43,68,.72,false);Tree(d,63,70,.98,true);Tree(d,87,76,.5,false);
            Lamp(d,59,88,1.18);
            if(right)Cube(d,80,80,4,3,"D7E8A6","83AB69","659253");
        });
    }
    public static ImageSource Avatar(string name,bool world){
        int v=0;foreach(char c in name)v=(v*37+(int)c)&0xffff;
        return Draw(50,50,delegate(DrawingContext d){
            d.PushClip(new RectangleGeometry(new Rect(0,0,50,50),12,12));
            if(world){
                RectF(d,Grad("205562","122D42",56),0,0,50,50);
                Cube(d,25,20,17,14,"C28755","95604D","61443B");
                Cube(d,25,16,17,6,"8DE680","4CBA76","2B875C");
                Cube(d,24,11,5,6,"A1F29A","42A675","328568");
                RectF(d,B("D8B265"),15,30,4,4);RectF(d,B("844E37"),19,33,4,4);
                RectF(d,B("2FA274"),12,22,3,4);RectF(d,B("40794A"),33,20,4,5);
            }else{
                var c=new[]{"FFAF6C","6CCEEF","BAA4FF","72D8BC","F3A3AB","A4CC74"}[v%6];
                RectF(d,Grad(c,"344259",75),0,0,50,50);
                RectF(d,B("280F1728"),0,26,50,28);
                RectF(d,B(c),7,10,9,12);RectF(d,B(c),34,10,9,12);
                RectF(d,B("6B4F55"),10,13,5,6);RectF(d,B("6B4F55"),35,13,5,6);
                RectF(d,B(c),7,19,36,21);RectF(d,B(c),13,16,24,4);
                RectF(d,B("FFF3D7"),7,31,10,9);RectF(d,B("FFF3D7"),33,31,10,9);
                RectF(d,B("FFF3D7"),15,34,20,10);
                RectF(d,B("192033"),13,24,5,7);RectF(d,B("192033"),32,24,5,7);
                RectF(d,Brushes.White,13,24,2,2);RectF(d,Brushes.White,32,24,2,2);
                RectF(d,B("273143"),21,32,8,5);RectF(d,B("273143"),24,37,2,3);
            }
            d.Pop();
        });
    }
}
}
