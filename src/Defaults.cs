using System;
using System.IO;
using System.Drawing;

namespace Tuanli {
    internal sealed partial class Settings {
        internal void ArchivePortraits(){
            Directory.CreateDirectory(Folder);
            string file="portraits-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".xml";
            using(var w=File.Open(Path.Combine(Folder,file),FileMode.CreateNew,FileAccess.Write))serializer.Serialize(w,Book);
        }
        internal bool HasBundledPets {
            get {return typeof(Life).Assembly.GetManifestResourceInfo("portrait.png")!=null;}
        }
        void LoadBundledPets(){
            if(!HasBundledPets)return;
            Book.FillEmptySlots();
            if(!File.Exists(FileName))Friend=File.Exists(Data)?(Companion)Book.Selected:Book.BobSlot==4?Companion.CustomB:Friend;
        }
    }
    public sealed partial class Life {
        internal void RestoreOriginals(){
            // Decode all three resources before changing the current slots.
            using(var defaults=new Life()){
                defaults.FillEmptySlots();
                ClearBob();
                for(int i=3;i<=4;i++){
                    if(Pictures[i]!=null)Pictures[i].Dispose();
                    Pictures[i]=defaults.Pictures[i];
                    defaults.Pictures[i]=null;
                }
                First=defaults.First;Second=defaults.Second;Cheer=defaults.Cheer;
                PortraitSlot=3;BobSlot=4;Dirty=true;
            }
        }
        // Read only the images exported from new, unpopulated care records.
        static byte[] BundledImage(string name){
            using(var source=typeof(Life).Assembly.GetManifestResourceStream(name))
            using(var bytes=new MemoryStream()){
                if(source==null)throw new InvalidDataException("安装包缺少伙伴图片。");
                source.CopyTo(bytes);
                return bytes.ToArray();
            }
        }
        static Bitmap OpenPicture(byte[] image){
            using(var stream=new MemoryStream(image))return Decode(stream);
        }
        internal void FillEmptySlots(){
            if(Count==3){
                First=BundledImage("portrait.png");
                Pictures[3]=OpenPicture(First);
                Pictures[3].Tag="square";
                PortraitSlot=3;Dirty=true;
            }
            if(Count==4 && PortraitSlot==3 && BobSlot==0){
                Second=BundledImage("bob.png");
                Cheer=BundledImage("cheer.png");
                Pictures[4]=OpenPicture(Second);
                Pictures[4].Tag=new BobPair(OpenPicture(Cheer));
                BobSlot=4;Dirty=true;
            }
        }
    }
}
