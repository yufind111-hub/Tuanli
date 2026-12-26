using System;
using System.IO;
namespace Tuanli {
    public sealed partial class Life {
        // Retain the v3.1 receipt dates, including receipts from the old December countdown.
        public string LastParcel="",LastParty="";
        internal Festival Today(DateTime date){return Surprises?FestivalDates.On(date):Festival.None;}
        internal bool PartyDue(DateTime date){
            return Today(date)!=Festival.None&&String.CompareOrdinal(DateKey(date),LastParty)>0;
        }
        internal bool Available(DateTime date){
            return Today(date)!=Festival.None&&String.CompareOrdinal(DateKey(date),LastParcel)>0;
        }
        internal int TakeParcel(DateTime date){
            if(!Available(date))return -1;
            int old=Coins;
            Coins=Math.Min(100000000,old+FestivalDates.Coins(Today(date)));
            LastParcel=DateKey(date);
            Log((Today(date)==Festival.SpringFestival?"拆开新春红包":"拆开节日礼物")+"，获得 "+(Coins-old)+" 金币");
            return Coins-old;
        }
        internal void ValidateFestivals(){
            DateTime date;
            if(!String.IsNullOrEmpty(LastParcel)&&!ReadDate(LastParcel,out date)||
               !String.IsNullOrEmpty(LastParty)&&!ReadDate(LastParty,out date))
               throw new InvalidDataException("节日记录的日期不正确。");
        }
    }
    internal sealed partial class Pet {
        void RefreshFestival(DateTime local,bool blocked){
            Festival prior=brain.Season;
            UpdateActors(local);
            if(prior!=brain.Season)Active();
            if(!Book.PartyDue(local)||blocked||brain.Party||brain.State!=Mood.Idle||
               brain.MessageUntil>brain.Time||brain.Event!=Surprise.None||route.InFlight||route.Attached)return;
            AtDesk(true);
            brain.Celebrate();
            Book.LastParty=Life.DateKey(local);Book.Dirty=true;
            FlushBook();Active();
        }
        void OpenGift(DateTime date){
            if(!brain.DisplayGift||brain.Season!=Book.Today(date))return;
            int coins=Book.TakeParcel(date);
            if(coins<0)return;
            brain.Unwrap(coins);
            UpdateActors(date);FlushBook();Active();
        }
    }
}
