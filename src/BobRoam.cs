using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace Tuanli {
    internal partial class CatArt {
        // Independent 3/4 poses drawn at 2730 x 1536. The goggles, eyes,
        // strap and bib all live on the same rigid capsule.
        // Keep the registration in source pixels. Cache the masked rigid
        // parts once so even a small desktop pet need not resample the sheet.
        readonly System.Collections.Generic.Dictionary<string,Bitmap> bobParts=
            new System.Collections.Generic.Dictionary<string,Bitmap>();
        RectangleF BobBounds(string outline){
            var r=PathOf(outline).GetBounds();r.Inflate(4,4);return r;
        }
        void PrepareBobParts(){
            if(bobParts.Count!=0)return;
            var canvas=g;
            try{
                using(var file=typeof(CatArt).Assembly.GetManifestResourceStream("bob-roam.png")??
                    File.OpenRead(Path.Combine("art","BobRoam.png")))
                using(var source=new Bitmap(file)){
                    foreach(string shape in new[]{ThreeLeft,ThreeRight,NearLeft,NearRight,GloveLeft,GloveRight,FarLeft,FarRight,ShoeLeft,ShoeRight}){
                        var r=BobBounds(shape);
                        var texture=new Bitmap((int)Math.Ceiling(r.Width*.60f),(int)Math.Ceiling(r.Height*.60f),
                            System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        bobParts.Add(shape,texture);
                        using(g=Graphics.FromImage(texture)){
                            g.SmoothingMode=SmoothingMode.AntiAlias;
                            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode=PixelOffsetMode.Half;
                            g.ScaleTransform(texture.Width/r.Width,texture.Height/r.Height);
                            g.TranslateTransform(-r.X,-r.Y);
                            Patch(source,shape);
                            if(shape==ThreeLeft||shape==ThreeRight)BobArmSocket(shape==ThreeRight);
                        }
                    }
                }
            }catch{
                ReleaseBobParts();throw;
            }finally{g=canvas;}
        }
        void ReleaseBobParts(){
            foreach(var part in bobParts.Values)part.Dispose();
            bobParts.Clear();
        }
        void BobPart(string shape){
            PrepareBobParts();
            var part=bobParts[shape];
            g.DrawImage(part,BobBounds(shape),new RectangleF(0,0,part.Width,part.Height),GraphicsUnit.Pixel);
        }
        const string FarLeft="M 380 1095 L 405 1091 C 411 1154 465 1195 469 1211 L 467 1222 C 466 1253 420 1252 402 1237 C 365 1209 378 1175 383 1140 Z";
        const string FarRight="M 2323 1091 L 2357 1098 C 2346 1141 2367 1184 2352 1212 C 2336 1252 2287 1262 2260 1229 C 2256 1200 2312 1164 2323 1132 Z";
        const float BobScale=.268f;
        const string ThreeLeft="M 509 300 C 674 170 993 193 1108 359 C 1135 405 1144 439 1147 454 L 1155 463 L 1156 516 L 1149 514 L 1152 722 C 1167 778 1158 865 1146 1012 C 1151 1137 1064 1228 905 1240 C 810 1248 664 1240 606 1228 C 505 1202 417 1165 410 1070 L 407 849 C 392 811 404 747 418 719 L 426 607 C 349 605 314 520 329 424 C 342 321 418 253 509 300 Z";
        const string ThreeRight="M 1586 455 C 1638 195 1982 155 2214 288 C 2316 248 2390 338 2398 442 C 2405 536 2364 592 2307 609 L 2314 711 C 2333 749 2342 792 2328 847 L 2320 1063 C 2314 1159 2207 1215 2097 1235 C 2013 1245 1883 1246 1808 1239 C 1669 1225 1579 1141 1576 1010 C 1565 853 1553 798 1571 720 L 1579 516 L 1572 516 L 1576 462 Z";
        const string NearLeft="M 1028 808 C 1032 770 1089 767 1095 806 C 1111 904 1123 1012 1117 1119 L 1056 1119 C 1060 1013 1047 900 1028 808 Z";
        const string NearRight="M 1629 801 C 1635 768 1685 778 1693 808 C 1675 927 1632 1014 1630 1117 L 1571 1117 C 1573 1016 1597 908 1629 801 Z";
        const string GloveLeft="M 1042 1117 C 1041 1108 1130 1110 1136 1116 L 1129 1148 C 1125 1178 1166 1261 1100 1272 C 1074 1290 1026 1278 1027 1246 C 996 1255 987 1216 1021 1190 C 1047 1170 1049 1150 1042 1117 Z";
        const string GloveRight="M 1555 1115 C 1556 1108 1642 1109 1645 1116 L 1639 1147 C 1634 1171 1688 1178 1688 1222 C 1689 1244 1675 1256 1657 1247 C 1650 1279 1619 1287 1585 1273 C 1541 1267 1549 1207 1556 1160 Z";
        const string ShoeLeft="M 769 1297 L 901 1301 L 906 1362 L 850 1370 L 844 1366 C 804 1377 751 1374 732 1367 C 727 1333 741 1322 769 1297 Z";
        const string ShoeRight="M 1818 1300 L 1945 1299 C 1973 1311 1998 1322 1992 1365 C 1969 1376 1913 1371 1872 1364 L 1866 1368 L 1817 1361 Z";
        const string BobFront="M 211 390 C 336 165 703 165 833 394 L 868 458 L 897 735 L 869 752 L 869 1004 C 858 1178 683 1220 587 1218 L 439 1217 C 273 1198 180 1128 176 1013 L 175 750 L 147 738 L 178 439 Z";

        void BobLeg(Upright p,Pose root,int side,PointF at,float pitch){
            bool right=p.Depth>.35f?p.Yaw>0:side>0;
            var hip=root.AtPoint(side*(26-6*p.Depth),249);
            var boot=At(at.X,at.Y,pitch,.253f,.268f);
            E(right?-22:22,-63,55,44,"242125");
            g.TranslateTransform(right?-1900:-818,-1372);
            BobPart(right?ShoeRight:ShoeLeft);End(boot);
            var leg=At(0,hip.Y-655*.365f,0,.365f,.365f);
            BobTrouser((at.X+(right?-5:5))/.365f,655+(at.Y-hip.Y)/.365f,pitch,hip.X/.365f);End(leg);
        }

        void BobRoamArm(Upright p,bool near){
            // Positive arm drive brings the support-side arm back. The wrist
            // follows slightly later, with the thumb still facing the toe.
            int side=near?p.Near:-p.Near;
            bool front=p.Depth<=.35f;
            bool right=front?side<0:p.Yaw>0;
            float swing=(float)p.Clock.Arm,follow=(float)p.Clock.Follow(near?1:-1);
            float reach=near?75:88;
            float x=side*(90+(reach-90)*p.Depth),y=155+6*(1-p.Depth);
            float tilt=-side*((near?18:22)*swing+3*(float)p.Clock.Swing+3*(1-p.Depth));
            var arm=At(x,y,tilt);
            float width=near||front?1:.88f;
            var shaft=At(0,0,right?-11:4.5f,width*BobScale,BobScale);
            g.TranslateTransform(right?-1662:-1062,-797);
            BobPart(right?NearRight:NearLeft);End(shaft);
            float lag=(float)(p.Near*6*follow);
            var glove=At(0,84,lag,BobScale,BobScale);
            if(near||front){
                g.TranslateTransform(right?-1599:-1087,-1114);
                BobPart(right?GloveRight:GloveLeft);
            }else{
                // The distant glove in the reference is partly covered by
                // denim. Continue the leather behind the visible fingers.
                E(0,54,39,59,"242024");
                g.TranslateTransform(right?-2328:-406,-1098);
                BobPart(right?FarRight:FarLeft);
                Box(right?2288:366,1091,80,27,10,"221E20");
                Box(right?2288:366,1090,80,10,5,"3E3535");
            }
            End(glove);
            End(arm);
        }
        // The supplied poses have a resting arm. Continue the vinyl below
        // the strap and the denim behind the glove for the entire swing.
        void BobArmSocket(bool right){
            var cut=g.Save();
            var outline=PathOf(right?ThreeRight:ThreeLeft);
            g.SetClip(outline,CombineMode.Intersect);
            var panel=right?"M 1563 804 C 1572 711 1681 737 1778 794 L 1774 1024 L 1563 1014 Z":
                "M 922 788 C 1032 734 1134 716 1152 807 L 1154 1012 L 926 1026 Z";
            using(var brush=new LinearGradientBrush(new Rectangle(right?1550:914,740,251,284),Color.Black,Color.Black,0f)){
                var tones=right?new[]{"EAB249","FFD558","FFDC61","FBD75E"}:new[]{"F3C54F","EFBD49","D6A146","B28C54"};
                brush.InterpolationColors=new ColorBlend(4){Positions=new[]{0f,.29f,.67f,1f},
                    Colors=new[]{ColorOf(tones[0]),ColorOf(tones[1]),ColorOf(tones[2]),ColorOf(tones[3])}};
                g.FillPath(brush,PathOf(panel));
            }
            // A continuous back panel of the original overalls supplies the
            // weave. Leave the existing front pocket and its seam untouched.
            var denim=right?"M 1556 1011 L 1738 1024 C 1717 1104 1722 1180 1760 1241 L 1554 1256 Z":
                "M 968 1025 L 1155 1010 L 1157 1254 L 936 1245 C 976 1145 972 1090 968 1025 Z";
            var cloth=g.Save();g.SetClip(PathOf(denim),CombineMode.Intersect);
            float k=BobArt.Sheet.Width/2730f;
            int start=right?1548:930;
            g.DrawImage(BobArt.Sheet,new RectangleF(start,1008,240,244),
                new RectangleF(2110*k,908*k,124*k,304*k),GraphicsUnit.Pixel);
            using(var shade=new LinearGradientBrush(new Rectangle(start,1005,244,260),
                ColorOf(right?"144B79A7":"381C2751"),ColorOf(right?"3D213967":"9E141E3E"),90f)){
                g.FillRectangle(shade,start,1008,240,244);
            }
            End(cloth);
            if(right){
                Line("385881",5,1566,1014,1790,1026);
                Line("A7B1BC",2,1566,1020,1790,1032);
                Arc("7033405C",6,1738,1026,1717,1104,1722,1180,1760,1241);
                Arc("889EB0BC",2,1732,1026,1711,1104,1716,1180,1754,1241);
            }else{
                Line("385881",5,913,1027,1155,1012);
                Line("A7B1BC",2,913,1033,1155,1018);
                Arc("90233351",6,968,1026,972,1090,976,1145,936,1245);
                Arc("7795A9B8",2,974,1026,978,1090,982,1145,942,1245);
            }
            End(cut);
        }
        void BobTurn(Brain b,Upright p){
            bool right=p.Yaw>0;
            bool profile=p.Depth>.35f;
            bool blink=Math.Max(b.Blink,fx.Lid)>.48f;
            var torso=At(0,0,0,profile?BobScale:.275f,profile?BobScale:.275f);
            if(profile){
                int center=right?1944:780;
                g.TranslateTransform(-center,-216);
                BobPart(right?ThreeRight:ThreeLeft);
                if(blink){
                    for(int j=0;j<2;j++){
                        float x=right?(j==0?2026:2253):(j==0?446:648);
                        float radius=(j==0)==right?102:76;
                        E(x,449,radius,116,"FACB51");
                        Arc("714332",7,x-radius+10,446,x-31,484,x+31,484,x+radius-10,446);
                    }
                }
                for(int j=-1;j<=1;j++){
                    float x=center+j*22;
                    Arc("382D2B",4,center,221,x-50,171+j*9,x-122,184+j*7,x-165,223+j*6);
                    Arc("382D2B",4,center,221,x+40,176+j*9,x+122,183+j*7,x+157,224+j*6);
                }
            }else{
                g.TranslateTransform(-522,-217);Patch(BobArt.Sheet,BobFront);
                if(blink)for(int j=0;j<2;j++){
                    float x=370+300*j;
                    E(x,448,124,120,"F7C648");Arc("714332",8,x-109,443,x-48,481,x+40,483,x+110,444);
                }
                for(int i=-3;i<=3;i++){
                    float x=522+i*41,y=235+i*i*3;
                    Arc("433631",3,x,y,x-i*5,y-23,x+i*6,y-37,x+i*13,y-48);
                }
            }
            End(torso);
        }
    }
}
