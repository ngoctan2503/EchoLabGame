using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EchoLab.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoLab.Editor
{
    [InitializeOnLoad]
    public static class FiveRoutes
    {
        private const string Output="Logs/FiveRoutes.txt";
        private const string Pending="EchoLab.RouteTest";
        private static IEnumerator test;
        private static int frame;
        private static EchoGame game;
        private static LabPuzzle lab;
        private static int current;
        private static bool background;

        static FiveRoutes() { EditorApplication.update += Tick; }

        public static void BakeAndRun()
        {
            FiveLabBuilder.Generate();
            Run();
        }

        [MenuItem("ECHO LAB/Tests/Play five routes")]
        public static void Run()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Output,"");
            if (Application.isBatchMode) WideScreen();
            EditorSceneManager.OpenScene(EchoSceneCatalog.Level01Path);
            SessionState.SetBool(Pending,true);
            EditorApplication.isPlaying=true;
        }

        // Chỉ chọn kích thước ảnh chụp trong phiên kiểm thử nền.
        private static void WideScreen()
        {
            var assembly=typeof(EditorWindow).Assembly;
            var viewType=assembly.GetType("UnityEditor.GameView");
            var view=EditorWindow.GetWindow(viewType);
            var sizes=assembly.GetType("UnityEditor.GameViewSizes");
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
            var instance=sizes.BaseType.GetProperty("instance",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var group=sizes.GetProperty("currentGroup",flags).GetValue(instance);
            var names=(string[])group.GetType().GetMethod("GetDisplayTexts",flags).Invoke(group,null);
            int idx=Array.FindIndex(names,n=>n.Contains("1920x1080"));
            if(idx>=0) viewType.GetProperty("selectedSizeIndex",flags).SetValue(view,idx);
            view.Focus();
            view.Repaint();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                if (SessionState.GetBool("EchoLab.Done",false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool("EchoLab.Done",false);
                    if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt("EchoLab.Code",1));
                }
                return;
            }
            if (test==null && SessionState.GetBool(Pending,false) && EchoGame.Instance && EchoGame.Instance.HUD)
            {
                SessionState.SetBool(Pending,false);
                background=Application.runInBackground;
                Application.runInBackground=true;
                test=Play();
            }
            if (test==null || Time.frameCount==frame) return;
            frame=Time.frameCount;
            int code=0;
            try
            {
                if (test.MoveNext()) return;
                Log("PASS ALL FIVE LEVELS");
            }
            catch (Exception ex) { Log("FAIL "+ex); Debug.LogException(ex); code=1; }
            test=null;
            Application.runInBackground=background;
            SessionState.SetInt("EchoLab.Code",code);
            SessionState.SetBool("EchoLab.Done",true);
            EditorApplication.isPlaying=false;
        }

        private static void Log(string message) => File.AppendAllText(Output,message+"\n");
        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception(name);
            Log("PASS "+name);
        }

        private static Vector3 Point(int index)
        {
            Vector2Int p=lab.rooms[index];
            return new Vector3(p.x,0,p.y);
        }

        // Dùng collider thật để kiểm tra đường đi thay vì dịch chuyển xuyên tường.
        private static void Move(Vector3 goal)
        {
            var cc=game.Player.GetComponent<CharacterController>();
            for (int i=0;i<200;i++)
            {
                Vector3 delta=goal-cc.transform.position;
                delta.y=0;
                if (delta.magnitude<.08f) return;
                cc.Move(Vector3.ClampMagnitude(delta,.15f)+Vector3.down*.025f);
            }
            throw new Exception("Blocked "+cc.transform.position+" -> "+goal);
        }

        private static void Go(int target)
        {
            var previous=new Dictionary<int,int>{{current,-1}};
            var queue=new Queue<int>();
            queue.Enqueue(current);
            while (queue.Count>0)
            {
                int node=queue.Dequeue();
                foreach(var edge in lab.links)
                {
                    if (edge.x!=node && edge.y!=node) continue;
                    int next=edge.x==node ? edge.y : edge.x;
                    if (previous.ContainsKey(next)) continue;
                    previous[next]=node;
                    queue.Enqueue(next);
                }
            }
            var path=new Stack<int>();
            for (int i=target; i!=current; i=previous[i]) path.Push(i);
            Move(Point(current));
            foreach(int i in path) Move(Point(i));
            current=target;
        }

        private static int Room(Vector3 pos) => Enumerable.Range(0,9).OrderBy(i=>(Point(i)-pos).sqrMagnitude).First();

        private static void Touch(LabDeviceType type,int index=0)
        {
            var device=lab.devices.Single(d=>d.kind==type && d.index==index);
            var p=device.transform.position;
            Go(Room(p));

            if (type==LabDeviceType.Instrument)
            {
                Vector3 offset=lab.level==5 ? new Vector3(2.8f,0,.72f) : Vector3.forward*(lab.level==3?.52f:-.52f);
                Move(Point(current)+offset);
            }
            else if (type==LabDeviceType.Note) Move(Point(current)+Vector3.right*1.55f);
            else if (type==LabDeviceType.Button || type==LabDeviceType.Item)
            {
                Vector3 forward=lab.lid.forward;
                Move(Point(current)+forward*.4f);
            }
            else Move(Point(current)+Vector3.left*.72f);
            var eye=game.playerCamera.transform;
            eye.rotation=Quaternion.LookRotation(p-eye.position);
            Physics.SyncTransforms();
            game.UpdateFocus();
            Check(game.Focus==device,"Ray "+device.label+" from "+eye.position+" to "+p);
            lab.Use(device);
        }

        private static void Aim(Vector3 position)
        {
            var eye=game.playerCamera.transform;
            eye.rotation=Quaternion.LookRotation(position-eye.position);
            Physics.SyncTransforms();
            game.UpdateFocus();
        }

        private static IEnumerator CheckCabinet(LabCabinet cabinet)
        {
            Go(cabinet.roomIndex);
            Move(cabinet.transform.position-cabinet.transform.forward*1.62f);
            Aim(cabinet.transform.position+Vector3.up*1.2f);
            Check(game.Focus && game.Focus.kind==LabDeviceType.Cabinet,"Shutter blocks contents");
            lab.Use(game.Focus);
            float until=Time.time+.45f;
            while(Time.time<until) yield return null;
            Aim(cabinet.inside.transform.position+Vector3.up*(cabinet.shelter?.3f:0));
            Check(cabinet.Accessible && game.Focus==cabinet.inside,"Reach "+cabinet.inside.label);
            yield return null;
            if (cabinet.shelter)
            {
                var monster=game.monster;
                var agent=monster.GetComponent<UnityEngine.AI.NavMeshAgent>();
                agent.Warp(Point(current)+Vector3.right*2.94f-Vector3.forward*1.5f);
                monster.transform.rotation=Quaternion.identity;
                Vector3 pos=monster.transform.position;
                Physics.SyncTransforms();
                Check(monster.CanSee(game.Player.transform.position) && !monster.CanSee(pos-Vector3.forward*.6f)
                    && !monster.CanSee(pos+Vector3.forward*7f) && !monster.CanSee(pos+Vector3.right),"Vision cone");
                monster.Pursue();
                while(game.Phase==GamePhase.Scare) yield return null;
                game.Player.SetControlEnabled(false);
                lab.Use(cabinet.inside);
                Check(game.Hideout==cabinet,"In shelter");
                until=Time.time+4;
                while(monster.State!=MonsterState.Search && Time.time<until && game.InControl) yield return null;
                Check(monster.State==MonsterState.Search && !cabinet.Open,"Lost sight and searching");
                ScreenCapture.CaptureScreenshot(game.IsPlaying?"Logs/Hide.png":"Logs/EarlyHide.png");
                until=Time.time+7;
                while(monster.State==MonsterState.Search && Time.time<until && game.InControl) yield return null;
                Check(monster.State==MonsterState.Patrol,"Patrol resumes");
                game.LeaveLocker();
                Check(!game.Hideout && cabinet.Open,"Left shelter");
                cabinet.Toggle();
                game.Retry();
                current=0;
                game.Player.SetControlEnabled(false);
                yield break;
            }
            ScreenCapture.CaptureScreenshot("Logs/Supply"+lab.level+".png");
            yield return null; yield return null;
            lab.Use(cabinet.inside);
            Check(!cabinet.inside.gameObject.activeSelf,"Collected");
            Aim(cabinet.transform.position-cabinet.transform.forward*.79f+Vector3.up*2.36f);
            Check(game.Focus && game.Focus.kind==LabDeviceType.Cabinet,"Close switch");
            lab.Use(game.Focus);
            Check(!cabinet.Open,"Closed");
        }

        private static IEnumerator CheckEarlyCapture()
        {
            var monster=game.monster;
            var agent=monster.GetComponent<UnityEngine.AI.NavMeshAgent>();
            string bag=lab.SupplySummary;
            agent.Warp(Point(0)+Vector3.forward*2.4f);
            monster.transform.rotation=Quaternion.Euler(0,180,0);
            game.EmitNoise(game.Player.transform.position,13f);
            Check(monster.State==MonsterState.Investigate,"Hears noise before recording");
            float limit=Time.realtimeSinceStartup+12;
            while (game.Phase==GamePhase.Exploring && monster.State!=MonsterState.Chase && Time.realtimeSinceStartup<limit)
                yield return null;
            while (game.Phase==GamePhase.Scare && Time.realtimeSinceStartup<limit) yield return null;
            Check(monster.State==MonsterState.Chase && game.Phase==GamePhase.Exploring,"Detection resumes exploration");
            while (game.Phase!=GamePhase.GameOver && Time.realtimeSinceStartup<limit) yield return null;
            Check(game.Phase==GamePhase.GameOver && !lab.Installed,"Caught before recording");
            Click("THỬ LẠI");
            current=0;
            game.Player.SetControlEnabled(false);
            Check(game.Phase==GamePhase.Exploring && game.Elapsed==0 && game.Echoes.Count==0 &&
                  lab.SupplySummary==bag && lab.Found.All(v=>v) && monster.State==MonsterState.Patrol,
                  "Retry keeps clues and supplies without starting clock");
        }

        private static void Click(string label)
        {
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .First(b=>b.GetComponentInChildren<Text>().text.StartsWith(label)).onClick.Invoke();
        }

        private static IEnumerator Sprint(params int[] route)
        {
            foreach (int room in route)
            {
                Vector3 target=room==-1 ? lab.exit.position : Point(room);
                float limit=Time.realtimeSinceStartup+18;
                while (true)
                {
                    if(Time.realtimeSinceStartup>limit) throw new Exception("Sprint blocked before "+target);
                    if(game.Phase==GamePhase.Scare) { yield return null; continue; }
                    if(game.Phase==GamePhase.Victory) yield break;
                    if(!game.IsPlaying) throw new Exception("Sprint interrupted "+game.Phase);
                    game.Player.SetControlEnabled(false);
                    Vector3 d=target-game.Player.transform.position; d.y=0;
                    if(d.magnitude<.09f) break;
                    game.Player.GetComponent<CharacterController>().Move(Vector3.ClampMagnitude(d,5.3f*Time.deltaTime)+Vector3.down*.02f);
                    yield return null;
                }
                current=room;
            }
            Log("PASS Sprint to "+current+" at "+game.Elapsed);
        }

        private static IEnumerator Play()
        {
            string[] answers={"BCA","CB"};
            for (int n=1;n<=5;n++)
            {
                float limit=Time.realtimeSinceStartup+24;
                while(!EchoGame.Instance || !EchoGame.Instance.HUD || EchoGame.Instance.Lab.level!=n)
                {
                    if (Time.realtimeSinceStartup>limit) throw new Exception("Load "+n);
                    yield return null;
                }
                game=EchoGame.Instance;
                game.VerificationInProgress=true;
                lab=game.Lab;
                current=0;
                Log("LEVEL "+n+" "+lab.title+"  "+Screen.width+"x"+Screen.height);
                for (int i=0;i<12;i++) yield return null;
                if(n==1)
                {
                    Check(game.Phase==GamePhase.DifficultyMenu,"Choose before play");
                    ScreenCapture.CaptureScreenshot("Logs/Difficulty.png");
                    yield return null; yield return null;
                    Click("TRUNG BÌNH");
                    float speed=game.Player.SprintSpeed;
                    Check(MonsterBrain.ChaseSpeed(speed,Difficulty.Easy)<speed &&
                        MonsterBrain.ChaseSpeed(speed,Difficulty.Normal)==speed &&
                        MonsterBrain.ChaseSpeed(speed,Difficulty.Hard)>speed,"Relative chase speeds");
                }
                Check(EchoGame.Mode==Difficulty.Normal,"Difficulty retained");
                Check(game.Phase==(n==1?GamePhase.Notebook:GamePhase.Exploring),"Entry");
                if(n==1)
                {
                    ScreenCapture.CaptureScreenshot("Logs/Notebook.png");
                    yield return null; yield return null;
                    Click("ĐÓNG SỔ");
                    foreach (var mode in new[]{Difficulty.Easy,Difficulty.Hard,Difficulty.Normal})
                    {
                        game.SetPhase(GamePhase.Paused);
                        Click("ĐỔI ĐỘ KHÓ");
                        Click(mode==Difficulty.Easy?"DỄ":mode==Difficulty.Hard?"KHÓ":"TRUNG BÌNH");
                        Check(game.Phase==GamePhase.Paused && EchoGame.Mode==mode,"Switch "+mode);
                        game.Resume();
                    }
                }
                game.Player.SetControlEnabled(false);
                var roots=game.gameObject.scene.GetRootGameObjects();
                var nodes=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
                Check(!nodes.Any(t=>t.GetComponents<Component>().Any(c=>!c)),"No missing scripts");
                Check(!nodes.SelectMany(t=>t.GetComponents<Renderer>()).Any(r=>r.sharedMaterials.Any(m=>!m || !m.shader.isSupported)),"Materials");
                if(n==1)
                {
                    for(int i=0;i<5;i++)yield return null;
                    ScreenCapture.CaptureScreenshot("Logs/Start.png");
                    yield return null; yield return null;
                }
                if (n>=3)
                {
                    var monster=game.monster;
                    Check(monster.isActiveAndEnabled && monster.State==MonsterState.Patrol,"Patrol on entry");
                    Vector3 start=monster.transform.position;
                    float patrolDeadline=Time.time+1.2f;
                    while(Time.time<patrolDeadline) yield return null;
                    Check(Vector3.Distance(start,monster.transform.position)>.5f && game.Elapsed==0,"Moving before ECHO");
                    game.SetPhase(GamePhase.Map);
                    Vector3 paused=monster.transform.position;
                    for(int i=0;i<4;i++) yield return null;
                    Check(Vector3.Distance(paused,monster.transform.position)<.05f,"Map pauses patrol");
                }
                else game.SetPhase(GamePhase.Map);
                if(n==5)
                {
                    yield return null; yield return null;
                    ScreenCapture.CaptureScreenshot("Logs/Map.png");
                    yield return null; yield return null;
                }
                game.Resume();
                game.Player.SetControlEnabled(false);
                foreach(var edge in lab.links)
                {
                    Go(edge.x); Move(Point(edge.y)); current=edge.y;
                }
                Check(lab.links.Length>=lab.roomNames.Count(s=>s!=""),"All corridors and loop");
                Go(Room(lab.exit.position));
                game.Player.GetComponent<CharacterController>().Move(lab.exit.position.normalized*7);
                Check(Vector3.Distance(game.Player.transform.position,lab.exit.position)>3.5f,"Shutter blocks shortcut");
                Touch(LabDeviceType.Recorder);
                Check(!game.IsPlaying,"No clock before pickup");
                Check(game.monster.isActiveAndEnabled==(n>=3),"Correct monster activation before ECHO");
                for(int i=0;i<2;i++)
                {
                    Touch(LabDeviceType.Note,(n+i)%2);
                    Check(game.Phase==GamePhase.Notebook,"Note collected");
                    game.Resume();
                    game.Player.SetControlEnabled(false);
                }
                foreach(var supply in lab.devices.Where(d=>d.kind==LabDeviceType.Supply))
                {
                    var collect=CheckCabinet(supply.GetComponentInParent<LabCabinet>());
                    while(collect.MoveNext()) yield return null;
                }
                if(n==3)
                {
                    var hide=CheckCabinet(Object.FindObjectsByType<LabCabinet>(FindObjectsSortMode.None).First(c=>c.shelter));
                    while(hide.MoveNext()) yield return null;
                    Check(game.Phase==GamePhase.Exploring && game.Elapsed==0,"Shelter before recording");
                    var encounter=CheckEarlyCapture();
                    while(encounter.MoveNext()) yield return null;
                }
                float until;
                if(n<=2)
                {
                    foreach(char c in n==2?"AB":"ABC") Touch(LabDeviceType.Button,c-'A');
                    Check(!lab.Unlocked,"Wrong input");
                    foreach(char c in answers[n-1]) Touch(LabDeviceType.Button,c-'A');
                    Check(lab.Unlocked,"Correct input");
                    until=Time.time+.55f;
                    while(Time.time<until) yield return null;
                    if(n==1)
                    {
                        var eye=game.playerCamera.transform;
                        eye.rotation=Quaternion.LookRotation(lab.lockStatus.transform.position-Vector3.up*.87f-eye.position);
                        for(int t=0;t<4;t++) yield return null;
                        ScreenCapture.CaptureScreenshot("Logs/Locker.png");
                        yield return null; yield return null;
                    }
                    Touch(LabDeviceType.Item);
                }
                else
                {
                    Touch(LabDeviceType.Instrument,2);
                    Check(!lab.Unlocked,"Rejected bad settings");
                    if(n==5)
                    {
                        Touch(LabDeviceType.Instrument,1);
                        Touch(LabDeviceType.Instrument,0);
                    }
                    else if(n==3)
                    {
                        Touch(LabDeviceType.Instrument,0);
                        Touch(LabDeviceType.Instrument,2);
                        Check(!lab.Unlocked,"No recording while scanning");
                        until=Time.time+10;
                        while(lab.readouts[1].text!="47" && Time.time<until) yield return null;
                        Touch(LabDeviceType.Instrument,1);
                        until=Time.time+.8f;
                        while(Time.time<until) yield return null;
                        Check(lab.readouts[1].text=="47","Held channel");
                    }
                    else
                    {
                        for(int k=0;k<5;k++) Touch(LabDeviceType.Instrument,0);
                        for(int k=0;k<2;k++) Touch(LabDeviceType.Instrument,1);
                    }
                    Touch(LabDeviceType.Instrument,2);
                    Check(lab.HasItem && lab.Unlocked,"Instrument complete");
                    yield return null;
                    ScreenCapture.CaptureScreenshot("Logs/Station"+n+".png");
                    yield return null; yield return null;
                }
                if (n>=3) Check(game.monster.isActiveAndEnabled && !lab.Installed && game.Elapsed==0,"Patrol during puzzle, clock off");
                Touch(LabDeviceType.Recorder);
                current=0;
                game.Player.SetControlEnabled(false);
                Check(game.IsPlaying && lab.Installed,"Recorder");
                yield return null;
                if(n>=3) Check(game.monster.State==MonsterState.Patrol,"Initial patrol");
                if(n==3)
                {
                    var hide=CheckCabinet(Object.FindObjectsByType<LabCabinet>(FindObjectsSortMode.None).First(c=>c.shelter));
                    while(hide.MoveNext()) yield return null;
                }
                game.SetPhase(GamePhase.Notebook);
                float frozen=game.Elapsed;
                yield return null; yield return null;
                Check(frozen==game.Elapsed,"Clock paused");
                game.Resume();
                game.Player.SetControlEnabled(false);
                Touch(LabDeviceType.Release);
                Check(!lab.Open,"Interlock blocks shortcut");
                if (n==4)
                {
                    game.Rewind();
                    Check(game.IsPlaying && game.Echoes.Count==0,"Off-pad hold keeps current loop");
                }
                int count=lab.plates.Length + (n==3 || n==5 ? 1 : 0);
                for(int i=0;i<count;i++)
                {
                    if (i==lab.plates.Length)
                    {
                        if (n==5)
                        {
                            while(game.Elapsed < .65f && game.IsPlaying) yield return null;
                            Touch(LabDeviceType.Release);
                            Check(!lab.Open,"Two pads alone are insufficient");
                        }
                        if (n==3)
                        {
                            game.Retry();
                            current=0;
                            var run=Sprint(0,4);
                            while(run.MoveNext()) yield return null;
                        }
                        Touch(LabDeviceType.Speaker);
                    }
                    else Go(Room(lab.plates[i].transform.position));
                    for(int t=0;t<5;t++) yield return null;
                    game.Rewind();
                    limit=Time.realtimeSinceStartup+6;
                    while(game.Phase==GamePhase.Rewinding && Time.realtimeSinceStartup<limit) yield return null;
                    Check(game.IsPlaying && game.Echoes.Count==i+1,"Echo "+(i+1));
                    current=0;
                    game.Player.SetControlEnabled(false);
                }
                if (n==3)
                {
                    var echo=game.Echoes[0];
                    var animator=echo.GetComponentInChildren<Animator>();
                    Check(animator && animator.runtimeAnimatorController,"Animated echo");
                    float peakError=0;
                    for(int sample=0;sample<120;sample++)
                        peakError=Mathf.Max(peakError,Mathf.Abs(echo.RecordedSpeed(1f+sample/90f)-5.3f));
                    Log("Sprint replay max speed error "+peakError+" m/s");
                    Check(peakError<.45f,"Smooth running window");
                    var run=Sprint(0,2);
                    while(run.MoveNext()) yield return null;
                    float fireAt=game.Echoes[0].Recording.events[0].time;
                    while(game.Elapsed<fireAt+.55f && game.IsPlaying) yield return null;
                    Check(lab.gateStatus.text.StartsWith("SÓNG"),"Received replay pulse");
                }
                while(game.Elapsed<.9f && game.IsPlaying) yield return null;
                Check(lab.plates.All(p=>p.Occupied),"Echo contacts");
                if(n==4)
                {
                    Go(Room(lab.plates[0].transform.position));
                    game.Rewind();
                    Check(game.IsPlaying && game.Echoes.Count==1,"Duplicate pad keeps first Echo");
                    game.SetPhase(GamePhase.Paused);
                    Click("TUA LẠI VÒNG");
                    current=0;
                    game.Player.SetControlEnabled(false);
                    Check(game.IsPlaying && game.Elapsed==0 && game.Echoes.Count==1,"Manual restart retains Echo");
                    while(game.Elapsed<.9f && game.IsPlaying) yield return null;
                    Touch(LabDeviceType.Valve,1); Touch(LabDeviceType.Release);
                    Check(!lab.Open,"Wrong valve order");
                    Touch(LabDeviceType.Valve,0);
                    float elapsed=game.Elapsed;
                    game.Rewind();
                    Check(game.IsPlaying && game.Elapsed==elapsed && game.Echoes.Count==1 &&
                        lab.ValveSeconds==14,"R at inlet preserves pressure and Echo");
                    yield return null; yield return null;
                    ScreenCapture.CaptureScreenshot("Logs/Valve.png");
                    var timed=Sprint(1,0,2,7);
                    while(timed.MoveNext()) yield return null;
                    Touch(LabDeviceType.Valve,1);
                    game.Rewind();
                    Check(game.IsPlaying && lab.ValveSeconds==0 && game.Echoes.Count==1,"R at outlet keeps filter");
                }
                Touch(LabDeviceType.Release);
                Check(lab.Open,"Release");
                until=Time.time+1.65f;
                while(Time.time<until && game.IsPlaying) yield return null;
                if(n==5) Check(!lab.Hunting && game.monster.isActiveAndEnabled,"No forced pursuit");
                if(n==2) Check(lab.Hunting && game.monster.GetComponent<UnityEngine.AI.NavMeshAgent>().isOnNavMesh,"Alarm response");
                while (game.Phase==GamePhase.Scare) yield return null;
                if (n==2)
                {
                    game.Lose();
                    while(game.Phase==GamePhase.Scare) yield return null;
                    Check(game.Phase==GamePhase.GameOver,"Captured");
                    Click("THỬ LẠI");
                    current=0;
                    game.Player.SetControlEnabled(false);
                    while(game.Elapsed<.9f && game.IsPlaying) yield return null;
                    Check(!lab.Open && lab.plates.All(p=>p.Occupied),"Retry resets gate, keeps Echoes");
                    Touch(LabDeviceType.Release);
                    until=Time.time+1.1f;
                    while(Time.time<until && game.IsPlaying) yield return null;
                }
                if (n==5 || n==2)
                {
                    var escape=n==5 ? Sprint(7,2,6,1,-1) : Sprint(3,0,1,-1);
                    while(escape.MoveNext()) yield return null;
                }
                else
                {
                    Go(Room(lab.exit.position));
                    Move(lab.exit.position);
                }
                yield return null; yield return null;
                Check(game.Phase==GamePhase.Victory,"Exit level "+n+" "+game.Phase+" "+game.Player.transform.position);
                if (n==5)
                {
                    var clock=Object.FindObjectsByType<Text>(FindObjectsSortMode.None).First(t=>t.text.StartsWith("01:"));
                    Check(clock.text=="01:27" || clock.text=="01:28","Epilogue clock starts before reset");
                    float deadline=Time.unscaledTime+6;
                    while(clock.text!="01:31" && Time.unscaledTime<deadline) yield return null;
                    Check(clock.text=="01:31" && game.Phase==GamePhase.Victory && Time.timeScale==0,"Reached second 91 while paused");
                    ScreenCapture.CaptureScreenshot("Logs/Finish.png");
                    yield return null; yield return null;
                    Click("CHƠI LẠI");
                }
                else Click("SANG MÀN");
                yield return null;
            }
            for (int i=0;i<15;i++) yield return null;
            Check(EchoGame.Instance.Lab.level==1 && EchoGame.Instance.Phase==GamePhase.Exploring,"Intro only once");
        }
    }
}
