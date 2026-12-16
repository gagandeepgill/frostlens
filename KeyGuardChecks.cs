using System;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

// FrostLens must never look alive while ignoring every key (audit 4): a
// second start, a picker that fails, an error in a tick, or a game window
// whose title gained a suffix. Runs on the mock game, no OCR needed.
static class KeyGuardChecks {
    public static void Run(Action<bool,string> expect){
        using(var frame=new Bitmap(1800,1369))
        using(var lens=new Lens(false,true)){
            Game.Fixture=frame;Game.Pointer=new Point(900,700);
            Game.AltDown=Game.ShiftDown=Game.InventoryDown=Game.OtherKey=Game.ClickDown=false;
            Game.Shots=0;
            Action finish=()=>{
                var wait=Stopwatch.StartNew();
                while(lens.Reading&&wait.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
            };
            // One Alt hold long enough to capture, then release.
            Func<bool> reads=()=>{
                int before=Game.Shots;
                Game.AltDown=false;lens.TestTick();
                Game.AltDown=true;lens.TestTick();Thread.Sleep(155);lens.TestTick();finish();
                Game.AltDown=false;lens.TestTick();
                return Game.Shots==before+1;
            };
            lens.TestTick();
            expect(reads(),"Alt reads on the mock game");

            lens.TestSecondStart();lens.TestTick();
            expect(!lens.DialogOpen && lens.TestNotice=="FrostLens is already running","a second start says so and opens no window");
            expect(reads(),"keys still read after a second start");

            lens.TestDialog(true);lens.TestTick();
            expect(lens.TestStatus=="Dialog open, checks paused","the tray says checks are paused while a dialog is open");
            lens.TestDialog(false);lens.TestTick();
            expect(lens.TestStatus!="Dialog open, checks paused","the paused line clears when the dialog closes");

            // --exit, a normal close and tray Exit all ask through RequestExit.
            lens.TestAskExit();
            expect(lens.TestExits==1,"an exit asked with no dialog open exits");
            lens.TestDialog(true);lens.TestAskExit();lens.TestTick();
            expect(lens.TestExits==1 && lens.TestStatus=="Exit asked: close the open dialog","an exit asked with a dialog open waits and says so");
            lens.TestTick();
            expect(lens.TestExits==1,"the waiting exit never closes the open dialog");
            lens.TestDialog(false);lens.TestTick();
            expect(lens.TestExits==2,"the waiting exit happens once the dialog closes");
            lens.TestTick();
            expect(lens.TestExits==2,"it happens once");
            lens.TestDialog(true);lens.TestEndSession();
            expect(lens.TestExits==3,"Windows ending the session exits even with a dialog open");
            lens.TestDialog(false);
            // Lens.AskExit is never called here: beside an installed FrostLens it
            // would close it. tests/close_check.ps1 covers it on the runner.

            lens.TestPick=()=>{throw new InvalidOperationException("picker failed");};
            bool threw=false;
            try{lens.TestChoose();}catch(InvalidOperationException){threw=true;}
            lens.TestPick=null;
            expect(threw && !lens.DialogOpen,"a picker that fails does not leave checks paused");
            expect(reads(),"keys read after the picker failed");

            lens.TestPick=()=>null;lens.TestChoose();lens.TestPick=null;
            expect(!lens.DialogOpen,"a cancelled picker resumes checks");

            lens.TestThrowOnce=true;
            Game.AltDown=true;
            try{lens.TestTick();}catch(InvalidOperationException ex){lens.TestRecover(ex);}
            expect(!lens.DialogOpen && lens.TestStatus=="Check failed, press again","an error in a tick is reported in the tray, not a dialog");
            expect(reads(),"the next press reads after an error in a tick");
            Game.Fixture=null;Game.AltDown=false;
        }
        using(var owner=Lens.Front()){
            expect(owner.TopMost && !owner.Visible && !owner.ShowInTaskbar,"dialog owner is topmost and never shown");
        }

        expect(Game.GameTitle("Path of Exile 2") && Game.GameTitle("Path of Exile 2 (DX12)"),"game title may gain a suffix");
        expect(!Game.GameTitle("Path of Exile") && !Game.GameTitle("path of exile 2") && !Game.GameTitle(null),"other titles are not the game");
        expect(Game.GameName("PathOfExile") && Game.GameName("PathOfExileSteam") && Game.GameName("PathOfExile_x64Steam"),"Steam and standalone process names match");
        expect(!Game.GameName("Code") && !Game.GameName(null),"other processes are not the game");
        int calls=0;
        Func<int,string> name=pid=>{calls++;return pid==7?"PathOfExileSteam":"explorer";};
        var game=new IntPtr(0x1234);
        bool all=true;
        for(int i=0;i<50;i++)all&=Game.GameProcess(game,7,name);
        expect(all && calls==1,"the game's process is looked up once per window, not per tick");
        expect(!Game.GameProcess(new IntPtr(0x2345),9,name) && calls==2,"a new foreground window is looked up again");
        expect(Game.GameProcess(game,7,name) && calls==3,"back to the game looks it up once more");
        expect(!Game.GameProcess(game,8,name) && calls==4,"a reused window handle with a new process is looked up again");
        Func<int,string> gone=pid=>{throw new ArgumentException("ended");};
        try{Game.GameProcess(new IntPtr(0x3456),11,gone);}catch(ArgumentException){}
        expect(Game.GameProcess(new IntPtr(0x3456),11,name)==false && calls==5,"a failed lookup is not cached");
    }
}
