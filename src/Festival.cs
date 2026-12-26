using System;
using System.Globalization;

namespace Tuanli {
    internal enum Festival { None, ChristmasEve, Christmas, NewYear, SpringFestival }
    internal static class FestivalDates {
        // The local clock is the only source of the festival day. Tests pin it so a
        // suite never depends on the date it happens to run.
        internal static Func<DateTime> Clock = () => DateTime.Now;
        static readonly ChineseLunisolarCalendar lunar=new ChineseLunisolarCalendar();
        internal static Festival On(DateTime local){
            if(local.Month==12&&local.Day==24)return Festival.ChristmasEve;
            if(local.Month==12&&local.Day==25)return Festival.Christmas;
            if(local.Month==1&&local.Day==1)return Festival.NewYear;
            if(local.Month<=2&&local>=lunar.MinSupportedDateTime&&local<=lunar.MaxSupportedDateTime&&
               lunar.GetMonth(local)==1&&lunar.GetDayOfMonth(local)==1)return Festival.SpringFestival;
            return Festival.None;
        }
        internal static int Coins(Festival day){
            switch(day){
                case Festival.NewYear:return 20;
                case Festival.SpringFestival:return 88;
                case Festival.ChristmasEve:return 24;
                case Festival.Christmas:return 25;
                default:return 0;
            }
        }
        internal static string Title(Festival day,int year){
            switch(day){
                case Festival.NewYear:return year+"  元旦快乐";
                case Festival.SpringFestival:return "新春大吉";
                case Festival.ChristmasEve:return "平安夜快乐";
                case Festival.Christmas:return "圣诞快乐";
                default:return "";
            }
        }
    }
    internal sealed partial class Brain {
        internal Festival Season {get;private set;}
        internal string Greeting {get;private set;}
        internal bool Unclaimed {get;private set;}
        internal bool ShowHat {get{return Season!=Festival.None;}}
        internal float SceneScale {get{return Party?.765f:ShowHat?.83f:1;}}
        internal const double PartySeconds=12;
        double partyStart=-100,openAt=-100;
        bool opened;
        internal bool Party {get{return Time-partyStart<PartySeconds;}}
        internal float PartyAge {get{return (float)(Time-partyStart);}}
        internal float OpenAge {get{return (float)(Time-openAt);}}
        internal bool HolidayJoy {get{return Party&&OpenAge>=0&&OpenAge<2.3;}}
        internal string GiftNote {get;private set;}
        internal bool ChristmasGift {get{return Season==Festival.ChristmasEve||Season==Festival.Christmas;}}
        internal bool DisplayGift {get{return (Unclaimed||ChristmasGift)&&!QuietGuest&&Stride==0&&!Sleeping&&!Playing&&State!=Mood.Drag;}}
        internal void SetDay(Festival day,int year,bool available){
            if(Season!=day){CancelParty();Season=day;Greeting=FestivalDates.Title(day,year);}
            Unclaimed=ShowHat&&available;
        }
        internal void Celebrate(){
            if(!ShowHat||QuietGuest||State!=Mood.Idle||Party)return;
            surprise=Surprise.None;Message=null;MessageUntil=0;
            partyStart=lastActivity=Time;openAt=Time+6.2;opened=false;
            nextTrick=Time+PartySeconds+3;
            if(Season==Festival.SpringFestival)
                GiftNote=new[]{"招财进宝，喵！","日子甜如蜜","年年有余","福气满满","新年蕉好运","万事如意"}[(int)Nature];
            else if(Season==Festival.NewYear)
                GiftNote=new[]{"新一年也陪着你","甜甜的第一天","向新的一年出发","许个新年愿望","新年一起加油","新岁常欢喜"}[(int)Nature];
            else GiftNote=new[]{"给你一颗小星星","送你冬日的甜蜜","一起等初雪呀","送你一串泡泡","香蕉也分你一半","祝你冬日快乐"}[(int)Nature];
            sounds.Play(Season==Festival.NewYear?Mood.Midnight:Season==Festival.SpringFestival?Mood.Spring:Mood.Chimes);
        }
        internal void Unwrap(int coins){
            Unclaimed=false;
            string note=coins==0?"金币已满，节日快乐":"收到了 "+coins+" 金币";
            if(Party){
                opened=true;openAt=Time;GiftNote=note;
                partyStart=Math.Max(partyStart,Time-PartySeconds+3.5);
            }else Say(note);
            sounds.Play(Mood.Dress);
        }
        internal string Banner {
            get{
                if(opened||OpenAge>=0)return GiftNote;
                if(PartyAge<2.65||!Unclaimed)return Greeting;
                if(ChristmasGift)return "点右下角拆礼物";
                return Season==Festival.SpringFestival?"点左下角拆红包":"点左下角拆礼物";
            }
        }
        internal int ChristmasBoxX {get{return Party?377:383;}}
        internal bool GiftHit(int x,int y){
            if(!DisplayGift)return false;
            if(ChristmasGift)return Math.Abs(x-ChristmasBoxX)<=(Party?53:38)&&y<=362&&
                (Party?PartyAge>.38f&&y>=224:y>=274);
            return Party?PartyAge>.38f&&x>=9&&x<=114&&y>=224&&y<=362:
                         x>=9&&x<=84&&y>=274&&y<=362;
        }
        internal void CancelParty(){partyStart=-100;openAt=-100;}
    }
}
