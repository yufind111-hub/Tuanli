using System;
using System.Windows.Forms;

namespace Tuanli {
    internal sealed partial class Pet {
        bool editingActions;
        void LoadActions(){
            try{brain.SetActions(new MotionLibrary(config.AiFolder,role.Id));}
            catch(Exception){brain.SetActions(null);Notice("动作库无法读取，已使用原动作。请检查当前角色的动作清单。");}
        }
        bool EditActions(Form parent){
            if(ending||editingActions)return false;
            bool wasPaused=paused;
            editingActions=true;paused=true;ApplySync();AtDesk(true);
            string id=role.Id;
            try{
                var library=new MotionLibrary(config.AiFolder,id);
                using(var dialog=new MotionStudio(library,role.Data.Name,config.AiFolder){TopMost=true,Icon=badge}){
                    dialog.ShowDialog(parent);
                    if(ending||role.Id!=id)return false;
                    brain.SetActions(library);
                    if(dialog.Audition!=null){
                        if(brain.Playing)brain.Play(false);
                        brain.CancelParty();Reveal();AtDesk(true);
                        brain.Actions.Play(dialog.Audition,brain);
                        Active();DrawFrame();return true;
                    }
                }
            }catch(Exception e){Notice("动作中心未能完成操作。"+e.Message);}
            finally{
                editingActions=false;paused=wasPaused;previous=Cursor.Position;previousButtons=MouseButtons;
                if(!ending){ApplySync();lastInput=brain.Time;Active();}
            }
            return false;
        }
    }
}
