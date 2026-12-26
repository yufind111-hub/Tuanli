using System;
using System.Globalization;
using System.IO;

namespace Tuanli {
    public sealed partial class Care {
        // Version 2 had no meeting dates. Start counting when this companion is first active in v3.
        public string MetOn="",PlayedOn="";
        public int AnniversaryYear,DailyActs;
        internal string Stage {
            get{return Level>=10?"心有灵犀":Level>=5?"默契拍档":Level>=3?"好朋友":"初相识";}
        }
        internal string Ability {
            get{return Level>=10?"投喂后星光庆祝":Level>=5?"双手击掌":Level>=3?"摸头蹭蹭":"一起敲键盘";}
        }
        internal string Next {
            get{return Level>=10?"已解锁全部动作":Level>=5?"10 级解锁星光庆祝":Level>=3?"5 级解锁双手击掌":"3 级解锁摸头蹭蹭";}
        }
        internal int DaysTogether(DateTime date){
            DateTime met;
            return Life.ReadDate(MetOn,out met)?Math.Max(1,(date.Date-met).Days+1):1;
        }
    }
    public sealed partial class Life {
        // Only a month and day are stored. A leap-year February is allowed.
        public int Birthday,Streak;
        public bool Surprises=true,Ledges=true,FourWays;
        internal int LastBonus {get;private set;}
        internal string CheckInMessage {get;private set;}
        internal static bool ValidBirthday(int value){
            int month=value/100,day=value%100;
            return value==0||(month>=1&&month<=12&&day>0&&day<=DateTime.DaysInMonth(2000,month));
        }
        internal static string DateKey(DateTime date){
            return date.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        }
        internal static bool ReadDate(string key,out DateTime date){
            return DateTime.TryParseExact(key,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
        }
        internal int ActiveStreak(DateTime today){
            DateTime last;
            if(!ReadDate(LastDate,out last))return 0;
            int elapsed=(today.Date-last).Days;
            return elapsed>=0&&elapsed<=1?Math.Max(1,Streak):0;
        }
        internal static int Bonus(int streak){
            return streak<1?0:streak%7==0?25:streak%7==3?10:0;
        }
        internal void Meet(DateTime today){
            var pet=Current;
            DateTime met;
            if(!ReadDate(pet.MetOn,out met)){
                pet.MetOn=DateKey(today);Dirty=true;return;
            }
            int years=today.Year-met.Year;
            if(years>0&&pet.AnniversaryYear<today.Year&&today.Date==met.AddYears(years)){
                pet.AnniversaryYear=today.Year;
                Log("和"+Name(Selected)+"相伴 "+years+" 周年，纪念日快乐！");
            }
        }
        bool UnlockRare(int id,bool ready){
            if(!ready||Has(id))return false;
            Owned|=1<<id;
            Log("获得稀有装扮「"+Styles[id]+"」");
            return true;
        }
        void RecordGrowth(int id,int slot,int before,DateTime today){
            Care pet=Pets[id];
            if(id==Selected)Meet(today);
            if(pet.Level!=before&&(pet.Level==3||pet.Level==5||pet.Level==10))
                Log(Name(id)+"学会了「"+pet.Ability+"」");
            UnlockRare(9,pet.Level>=5);
            if(FourWays||slot==2)return;
            string day=DateKey(today);
            if(pet.PlayedOn!=day){pet.PlayedOn=day;pet.DailyActs=0;}
            pet.DailyActs|=1<<slot;
            if(pet.DailyActs==27){
                FourWays=true;Log("解锁隐藏成就「默契四重奏」");
            }
        }
        void ValidateGrowth(){
            DateTime ignored;
            if(!ValidBirthday(Birthday)||Streak<0||Streak>Days||Streak>3652059||
               (LastDate.Length!=0&&!ReadDate(LastDate,out ignored)))
                throw new InvalidDataException("签到或生日设置不正确。");
            // A v2 save knows only the last check-in. Do not infer a streak from all-time days.
            if(Streak==0&&Days>0&&LastDate.Length!=0){Streak=1;Dirty=true;}
            foreach(var p in Pets){
                if((p.DailyActs&~27)!=0||p.AnniversaryYear<0||p.AnniversaryYear>9999||
                   (!string.IsNullOrEmpty(p.MetOn)&&!ReadDate(p.MetOn,out ignored))||
                   (!string.IsNullOrEmpty(p.PlayedOn)&&!ReadDate(p.PlayedOn,out ignored)))
                    throw new InvalidDataException("伙伴成长记录格式不正确。");
                UnlockRare(9,p.Level>=5);
            }
            UnlockRare(8,Streak>=7);
        }
    }
}
