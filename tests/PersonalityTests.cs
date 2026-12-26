using System;
using System.Collections.Generic;
using System.Drawing;
using Tuanli;

internal static class PersonalityTests {
    sealed class BobStub : IBobPortrait {}
    static void Check(bool good,string label){
        if(!good)throw new Exception(label);
        Console.WriteLine("Pass: "+label);
    }
    static readonly DateTime Noon=new DateTime(2026,4,18,12,0,0);

    static void Profiles(){
        var names=new HashSet<string>();
        using(var picture=new Bitmap(2,2)){
            for(int id=0;id<5;id++)using(var b=new Brain(new Random(17))){
                b.Friend=(Companion)id;
                if(id>=3){picture.Tag=id==3?(object)"square":new BobStub();b.Picture=picture;}
                b.Context(Noon,1,70,false);
                names.Add(b.Trait);
                if(b.Trait!=Brain.TraitFor(id,id==3,id==4))throw new Exception("mismatched character");
                int signatures=0;
                for(int i=0;i<1200;i++){
                    b.Tick(.05);
                    if(b.Event==Surprise.Signature)signatures++;
                }
                if(signatures==0)throw new Exception("no unique trick for "+b.Trait);
            }
        }
        Check(names.Count==5,"five independent temperaments and signature moves");
        using(var b=new Brain(new Random(10))){
            b.Context(Noon,1,5,false);b.Tick(.1);b.Nearby(.24f,0,true);
            Check(b.NearStrength>.4&&b.NearX>0,"cursor proximity and direction");
            b.Nearby(0,0,false);Check(b.NearStrength==0,"sync disabled clears proximity");
            b.Dress(9);b.Dress(10);Check(b.Theme==9,"rare accessories and bounds");
            b.Stride=1;
            for(int i=0;i<90;i++){
                b.Tick(1);
                if(b.State!=Mood.Idle||b.Event!=Surprise.None)throw new Exception("roam interrupted");
            }
            Check(b.Message==null,"travel defers idle tricks");
            b.Stride=0;b.Tick(.1);
            Check(!string.IsNullOrEmpty(b.Message),"low joy asks for care");
            b.Stride=1;b.Tick(40);
            Check(b.Sleeping,"roaming doesn't disable sleep");
        }
    }
    static void Calendar(){
        using(var b=new Brain(new Random(8))){
            b.Context(new DateTime(2026,1,1),1,90,true);b.Tick(1);
            Check(b.Event==Surprise.Birthday,"birthday takes priority over holiday");
            b.Tick(5);b.Context(new DateTime(2026,1,1),1,90,true);b.Tick(.1);
            Check(b.Event==Surprise.None,"calendar cue plays once");
            b.Context(new DateTime(2026,6,1,12,0,0),1,90,false);b.Tick(.1);
            Check(b.Event==Surprise.Festival,"new calendar day");
            b.Extras=false;b.Context(new DateTime(2026,12,25),1,90,false);b.Tick(1);
            Check(b.Event==Surprise.None,"surprises opt-out");
        }
        using(var b=new Brain(new Random(4))){
            b.Context(Noon.AddHours(11),1,90,false);b.Tick(1);b.Tick(44);
            Check(b.Event==Surprise.Night,"late work moon");
        }
        using(var b=new Brain(new Random(13))){
            b.Context(Noon,1,90,true);b.Say("已有提醒");b.Tick(1);
            Check(b.Event==Surprise.None&&b.Message=="已有提醒","existing message has priority");
            b.Tick(4);Check(b.Event==Surprise.Birthday,"queued celebration");
        }
    }
    static void Work(){
        using(var b=new Brain(new Random(5))){
            b.Context(Noon,1,85,false);
            for(int i=0;i<18;i++){b.Tick(.075);b.Key();}
            Check(b.Event==Surprise.Sprint,"fast typing streak");
            b.Tick(5);
            for(int i=0;i<18;i++){b.Tick(.075);b.Key();}
            Check(b.Event==Surprise.None,"burst cooldown");
            b.Extras=false;b.Tick(65);
            for(int i=0;i<18;i++){b.Tick(.075);b.Key();}
            Check(b.Event==Surprise.None,"disabled key surprises");
        }
        using(var b=new Brain(new Random(6))){
            for(int i=0;i<650;i++){b.Tick(1);b.Key();}
            b.Tick(48);
            for(int i=0;i<600;i++){b.Tick(1);b.Mouse(false);}
            Check(b.Event==Surprise.None,"work interrupted by long inactivity");
            for(int i=0;i<601;i++){b.Tick(1);b.Mouse(false);}
            b.Tick(.9);
            Check(b.Event==Surprise.Break&&!b.Sleeping&&b.Drowsiness>.7,"twenty active minutes give a light snooze");
            b.Feed();Check(b.Event==Surprise.None&&b.State==Mood.Feed,"direct interaction takes priority");
        }
    }
    static void Group(){
        using(var b=new Brain(new Random(14))){
            b.QuietGuest=true;
            b.Context(Noon.AddHours(11),1,85,true);
            for(int i=0;i<18;i++){b.Tick(.075);b.Key();}
            Check(b.Event==Surprise.None&&b.Message==null,"guest skips birthday and typing announcements");
            bool signature=false;
            for(int i=0;i<1200;i++){
                b.Tick(.05);
                if(b.Event==Surprise.Signature)signature=true;
            }
            Check(signature&&b.Message==null,"guest keeps signature without a night announcement");
            b.Context(Noon.AddHours(11),1,10,false);
            for(int i=0;i<600;i++)b.Tick(.05);
            Check(b.Message==null,"guest skips low joy requests");
        }
    }
    static void Bond(){
        foreach(int level in new[]{1,3,5,10})using(var b=new Brain(new Random(21))){
            b.Context(Noon,level,80,false);
            b.Stroke(50);
            if(b.Nuzzle!=(level>=3))throw new Exception("nuzzle level");
            b.Tick(1.7);
            if(b.StarParty)throw new Exception("meal effect on non-meal");
            b.HighFive(1);
            if(b.DoubleFive!=(level>=5))throw new Exception("double high five level");
            b.Feed();b.Tick(2.8);
            if(b.StarParty!=(level>=10))throw new Exception("meal reward level");
        }
        Check(true,"level 3, 5 and 10 action unlocks");
    }
#if FLAIR_PREVIEW
    // Compile against the art sources to inspect effects with the same framing as the desktop.
    static void Preview(){
        using(var sheet=new Bitmap(1200,765))
        using(var g=Graphics.FromImage(sheet))
        using(var art=new CatArt())
        using(var sponge=new Bitmap("portrait.png"))
        using(var bob=new Bitmap("bob.png"))
        using(var pair=new BobPair(new Bitmap("cheer.png"))){
            bob.Tag=pair;sponge.Tag="square";
            g.Clear(Color.FromArgb(255,249,234));
            for(int j=0;j<12;j++)using(var b=new Brain(new Random(4))){
                b.Friend=(Companion)(j%5);b.Theme=1;
                if(j%5==3)b.Picture=sponge;
                if(j%5==4)b.Picture=bob;
                b.Context(j==11?Noon.AddHours(11):Noon,10,90,j==5);
                if(j<5){
                    for(int i=0;i<1400&&b.Event!=Surprise.Signature;i++)b.Tick(.05);
                    b.Tick(1.2);
                }
                if(j==5){b.Tick(1);b.Tick(1.2);}
                if(j==6)for(int i=0;i<26;i++){b.Key();b.Tick(.065);}
                if(j==7){for(int i=0;i<1201;i++){b.Tick(1);b.Key();}b.Tick(1.2);}
                if(j==8){b.HighFive(-1);b.Tick(.5);}
                if(j==9){b.Feed();b.Tick(3.3);}
                if(j==10){b.Stroke(40);b.Tick(.48);}
                if(j==11){b.Tick(1);b.Tick(44);b.Tick(1.1);}
                var state=g.Save();g.TranslateTransform(j%4*300,j/4*255);
                art.Frame(g,300,255,b,0,0);g.Restore(state);
            }
            sheet.Save("build/personality-poses.png",System.Drawing.Imaging.ImageFormat.Png);
        }
    }
#endif
    static void Main(){
        Profiles();Calendar();Work();Group();Bond();
#if FLAIR_PREVIEW
        Preview();
#endif
    }
}
