using UnityEngine;
using UnityEngine.InputSystem;

namespace Mater
{
    // Coordinates in the supplied sheets are measured from the top left.
    public sealed partial class WorldHud : MonoBehaviour
    {
        RenderTexture action, compass, target;
        readonly Texture[] slots=new Texture[6];
        public void SetSlot(int index,Texture icon) => slots[index]=icon;
        RenderTexture atlas;
        Camera overhead;
        IGameServer game;
        Playground player;
        CampView camps;
        Transform playerHead;
        GUIStyle nameplate;
        string playerCaption;
        readonly System.Collections.Generic.List<Rect> occupied=new();
        bool valley;
        Vector3 center;
        float coverage, nextCapture;
        int zoom=1, selection=-1, menu=-1;
        int lastStrike, priorSelection;
        float nearestHit;
        GUIStyle style;
        Font font;
        static readonly string[] Animals={"Lis","Dzik","Wilk leśny","Ryś"};
        static readonly string[] Titles={"Ekwipunek","Wojownik","Ustawienia"};
        static readonly Color Ivory=new(1,.92f,.74f);
        float Scale=>Mathf.Min(Screen.width/1600f,Screen.height/980f);
        float W=>Screen.width/Scale;
        float H=>Screen.height/Scale;
        Rect Bar=>new((W-1324)/2,H-196,1324,180);
        Rect Map=>new(W-321,18,300,308);

        public void Bind(IGameServer server,bool world)
        {
            if(game!=null) game.Hit-=OnHit;
            BindLoot(server);
            game=server;
            Selected=hovered=-1;
            notice=null;
            player=GetComponent<Playground>();
            camps=GetComponent<CampView>();
            foreach(var bone in player.actor.GetComponentsInChildren<Transform>())
                if(bone.name=="Head"){playerHead=bone;break;}
            playerCaption=$"Lv. {game.PlayerLevel}  {game.PlayerName}";
            game.Hit+=OnHit;
            valley=world;
            lastStrike=selection=menu=-1;
            if(action) return;
            action=Sheet("Action",new Vector4(16,214,1520,418),22);
            for(int i=2;i<6;i++) SetSlot(i,Resources.Load<Texture2D>("Hud/Skill"+(i+1)));
            compass=Sheet("Map",new Vector4(101,91,769,775),36);
            target=Sheet("Target",new Vector4(299,225,1476,394),32);
            font=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","DejaVu Serif","Arial"},30);
            atlas=new RenderTexture(768,768,24);
            overhead=new GameObject("Local map").AddComponent<Camera>();
            overhead.enabled=false;
            overhead.orthographic=true;
            overhead.transform.rotation=Quaternion.Euler(90,0,0);
            overhead.targetTexture=atlas;
            overhead.clearFlags=CameraClearFlags.SolidColor;
            overhead.backgroundColor=new Color(.12f,.16f,.10f);
            overhead.allowHDR=false;
            overhead.farClipPlane=400;
            overhead.useOcclusionCulling=false;
        }

        static RenderTexture Sheet(string name,Vector4 frame,float bevel)
        {
            var source=Resources.Load<Texture2D>("Hud/"+name);
            var sheet=new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32);
            var material=new Material(Resources.Load<Shader>("Hud/FrameMask"));
            material.SetVector("_Frame",frame);
            material.SetFloat("_Bevel",bevel);
            material.SetFloat("_Map",name=="Map"?1:0);
            var prior=RenderTexture.active;
            Graphics.Blit(source,sheet,material);
            RenderTexture.active=prior;
            Destroy(material);
            return sheet;
        }

        void OnHit(int index,int amount)
        {
            if(index<0) return;
            // Each combo swing or skill pulse may hit several targets in any order.
            if(lastStrike!=game.StrikeId)
            {
                lastStrike=game.StrikeId;
                priorSelection=Selected;
                nearestHit=float.PositiveInfinity;
            }
            if(!Selectable(index))
            {
                if(Selected==index) Selected=-1;
                return;
            }
            float distance=index==priorSelection ? -1 : (game.Enemies[index].Position-game.Position).sqrMagnitude;
            if(distance>=nearestHit) return;
            nearestHit=distance;
            Selected=index;
        }

        void OnDestroy()
        {
            if(game!=null) game.Hit-=OnHit;
            if(game!=null) game.Collected-=OnCollected;
            if(overhead) Destroy(overhead.gameObject);
            if(atlas) {atlas.Release();Destroy(atlas);}
            foreach(var sheet in new[]{action,compass,target}) if(sheet) {sheet.Release();Destroy(sheet);}
            if(font) Destroy(font);
        }

        float Span=> (valley?200f:44f)*Mathf.Pow(2,1-zoom);

        void LateUpdate()
        {
            if(game==null) return;
            RenderLoot();
            var p=game.Position;
            if(coverage==Span*1.6f && (p-center).sqrMagnitude<Span*Span*.045f && (valley || Time.time<nextCapture)) return;
            center=p;
            coverage=Span*1.6f;
            nextCapture=Time.time+1;
            overhead.orthographicSize=coverage*.5f;
            overhead.transform.position=p+Vector3.up*(valley?210:42);
            bool fog=RenderSettings.fog;
            try
            {
                RenderSettings.fog=false;
                overhead.Render();
            }
            finally { RenderSettings.fog=fog; }
        }

        public bool HandlePointer()
        {
            var mouse=Mouse.current;
            var keys=Keyboard.current;
            var pad=Gamepad.current;
            ReadPickup(keys,pad);
            Requested=ReadSkill(keys,pad);
            hovered=-1;
            if(Selected>=0 && !Selectable(Selected)) Selected=-1;
            if(keys?.tabKey.wasPressedThisFrame==true || pad?.rightStickButton.wasPressedThisFrame==true)
                CycleTarget();
            if(keys?.escapeKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true && pad.rightShoulder.isPressed==false)
                Selected=-1;
            if(pad?.rightShoulder.isPressed==true) return false;
            if(keys?.equalsKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true) Zoom(1);
            if(keys?.minusKey.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true) Zoom(-1);
            if(pad?.dpad.left.wasPressedThisFrame==true || pad?.dpad.right.wasPressedThisFrame==true)
            {
                selection=selection<0?0:(selection+(pad.dpad.right.wasPressedThisFrame?1:2))%3;
                menu=-1;
            }
            if(selection>=0 && pad?.buttonSouth.wasPressedThisFrame==true) Toggle(selection);
            if(keys?.escapeKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true) menu=selection=-1;
            if(keys?.iKey.wasPressedThisFrame==true) Toggle(0);
            if(keys?.cKey.wasPressedThisFrame==true) Toggle(1);
            if(mouse==null) return false;
            var pt=mouse.position.ReadValue();
            pt=new Vector2(pt.x,Screen.height-pt.y)/Scale;
            if(Map.Contains(pt))
            {
                if(mouse.leftButton.wasPressedThisFrame)
                {
                    if(Minus.Contains(pt)) Zoom(-1);
                    if(Plus.Contains(pt)) Zoom(1);
                }
                return true;
            }
            if(menu>=0 && Popup.Contains(pt))
            {
                if(mouse.leftButton.wasPressedThisFrame && menu==2) Zoom(pt.x<Popup.center.x?-1:1);
                return true;
            }
            if(!Bar.Contains(pt)) return LootPointer(pt,mouse.leftButton.wasPressedThisFrame);
            for(int i=0;i<4;i++)
                if(SkillRect(i).Contains(pt))
                {
                    hovered=i;
                    if(mouse.leftButton.wasPressedThisFrame) Requested=(WarriorSkill)(i+1);
                }
            if(mouse.leftButton.wasPressedThisFrame)
                for(int i=0;i<3;i++) if(Button(i).Contains(pt)) Toggle(i);
            return true;
        }

        void Toggle(int i){selection=i;menu=menu==i?-1:i;}
        void Zoom(int change)=>zoom=Mathf.Clamp(zoom+change,0,3);
        Rect Button(int i)=>new(Bar.x+1068+82*i,Bar.y+31,75,76);
        Rect Minus=>new(Map.x+220,Map.y+264,30,30);
        Rect Plus=>new(Map.x+254,Map.y+264,30,30);
        Rect Popup=>new(Bar.xMax-404,Bar.y-128,400,115);

        static void Region(Texture sheet,Rect dest,float x,float y,float w,float h)
        {
            GUI.DrawTextureWithTexCoords(dest,sheet,new Rect(x/sheet.width,1-(y+h)/sheet.height,w/sheet.width,h/sheet.height));
        }
        static void Box(Rect r,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        void Text(Rect rect,string value,int size)
        {
            style.fontSize=size;
            style.normal.textColor=style.hover.textColor=Color.black;
            GUI.Label(new Rect(rect.x+2,rect.y+2,rect.width,rect.height),value,style);
            style.normal.textColor=style.hover.textColor=Ivory;
            GUI.Label(rect,value,style);
        }

        internal static string EnemyName(Enemy e,int index) =>
            e.Camp!=null ? CampView.RoleName(e) :
            !string.IsNullOrEmpty(e.Title) ? e.Title : Animals[index%Animals.Length];

        void DrawNameplates()
        {
            nameplate??=new GUIStyle(GUI.skin.label){
                alignment=TextAnchor.MiddleCenter,font=font,fontStyle=FontStyle.Normal,padding=new RectOffset()
            };
            occupied.Clear();
            if(game.Health>0)
            {
                var anchor=playerHead?playerHead.position+Vector3.up*.51f:player.actor.position+Vector3.up*2;
                Nameplate(anchor,playerCaption,new Color(.63f,1,.76f),true);
            }
            if(!camps) return;
            for(int i=0;i<game.Enemies.Count;i++)
            {
                var e=game.Enemies[i];
                if(e.Health<=0 || e.Role==Raider.Chest || (e.Position-game.Position).sqrMagnitude>28*28) continue;
                if(!camps.TryGetAnchor(e,out var point)) continue;
                Nameplate(point,$"Lv. {e.Level}  {EnemyName(e,i)}",e.Alert?new Color(1,.62f,.22f):Ivory,false);
            }
        }

        void Nameplate(Vector3 anchor,string caption,Color color,bool self)
        {
            var p=player.view.WorldToScreenPoint(anchor);
            if(p.z<=0 || p.x<0 || p.x>Screen.width || p.y<0 || p.y>Screen.height) return;
            float scale=Mathf.Max(.8f,Scale);
            nameplate.fontSize=Mathf.RoundToInt((self?20:18)*scale);
            float width=Mathf.Ceil(nameplate.CalcSize(new GUIContent(caption)).x)+8*scale;
            float height=25*scale;
            var rect=new Rect(Mathf.Round(p.x-width*.5f),Mathf.Round(Screen.height-p.y-height),width,height);
            for(int attempt=0;attempt<3;attempt++)
            {
                bool overlap=false;
                foreach(var used in occupied)
                    if(rect.Overlaps(used)){overlap=true;break;}
                if(!overlap) break;
                if(attempt==2) return;
                rect.y-=height;
            }
            occupied.Add(rect);
            nameplate.normal.textColor=nameplate.hover.textColor=new Color(0,0,0,.84f);
            var shadow=rect;
            shadow.position+=Vector2.one*Mathf.Max(1,scale);
            GUI.Label(shadow,caption,nameplate);
            nameplate.normal.textColor=nameplate.hover.textColor=color;
            GUI.Label(rect,caption,nameplate);
        }

        void OnGUI()
        {
            if(game==null || Event.current.type!=EventType.Repaint || !action) return;
            style??=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,font=font,padding=new RectOffset()};
            var prior=GUI.matrix;
            DrawNameplates();
            GUI.matrix=Matrix4x4.Scale(new Vector3(Scale,Scale,1));
            DrawLoot();
            DrawMap();
            DrawTarget();
            DrawBar();
            GUI.matrix=prior;
        }

        void DrawBar()
        {
            var r=Bar;
            Region(action,r,16,214,1505,204);
            float hp=(float)game.Health/LocalGameServer.MaxHealth;
            float stamina=Mathf.Clamp01(1-game.DodgeCooldown/.85f);
            Fill(new Rect(r.x+87,r.y+29,266,26),hp,116,648,82,23);
            Fill(new Rect(r.x+87,r.y+76,266,26),game.Mana/game.MaxMana,118,702,70,21);
            Text(new Rect(r.x+86,r.y+69,267,39),$"{Mathf.FloorToInt(game.Mana)}/{game.MaxMana:0}",25);
            Fill(new Rect(r.x+87,r.y+124,266,26),stamina,118,757,90,23);
            Text(new Rect(r.x+86,r.y+22,267,39),$"{game.Health}/{LocalGameServer.MaxHealth}",26);
            Text(new Rect(r.x+86,r.y+117,267,39),$"{Mathf.RoundToInt(stamina*100)}%",25);
            for(int i=0;i<slots.Length;i++)
                if(slots[i]) GUI.DrawTexture(i<2?new Rect(r.x+399+109*i,r.y+28,80,80):new Rect(r.x+410+109*i,r.y+24,68,68),slots[i],ScaleMode.ScaleToFit);
            DrawSkills();
            if(game.Combo>0 && hovered<0 && Time.time>=noticeUntil) Text(new Rect(W/2-140,r.y-51,280,42),$"Combo  {game.Combo} / 4",30);
            if(selection>=0) Box(Button(selection),new Color(1,.8f,.34f,.25f));
            if(menu>=0)
            {
                Box(Popup,new Color(.05f,.04f,.035f,.97f));
                Box(new Rect(Popup.x,Popup.y,Popup.width,2),Ivory);
                Text(new Rect(Popup.x,Popup.y+8,400,40),Titles[menu],28);
                string info=menu switch { 0=>$"Złoto  {game.CollectedGold}    •    Przedmioty  {game.CollectedItems}",1=>$"HP  {game.Health} / {LocalGameServer.MaxHealth}    •    Bieg 5 m/s",
                    _=>$"−      Minimapa  {Span:0} m      +" };
                Text(new Rect(Popup.x,Popup.y+48,400,57),info,23);
            }
        }

        void Fill(Rect area,float value,float x,float y,float w,float h)
        {
            if(value<=0) return;
            area.width*=value;
            Region(action,area,x,y,w,h);
        }

        void DrawTarget()
        {
            int best=Selected>=0 && Selectable(Selected)?Selected:-1;
            float score=best>=0?float.PositiveInfinity:0;
            for(int i=0;i<game.Enemies.Count;i++)
            {
                var e=game.Enemies[i];
                var d=e.Position-game.Position;
                if(e.Health<=0 || d.sqrMagnitude>400) continue;
                float alignment=Vector3.Dot(game.Facing,d.normalized);
                float priority=alignment>.55f?20+alignment-d.magnitude:0;
                if(priority>score){best=i;score=priority;}
            }
            if(best<0) return;
            var enemy=game.Enemies[best];
            var r=new Rect(W/2-320,24,640,92);
            Region(target,r,299,225,1177,169);
            float ratio=(float)enemy.Health/enemy.Capacity;
            if(ratio>0) Region(target,new Rect(r.x+18,r.y+58,604*ratio,20),335,599,350,34);
            string title=enemy.Camp!=null ? CampView.Caption(enemy) : EnemyName(enemy,best);
            Text(new Rect(r.x+118,r.y+3,433,46),title,30);
            Text(new Rect(r.x+8,r.y+4,104,46),enemy.Camp!=null && enemy.Role==Raider.Chest?"Cel":$"Lv. {enemy.Level}",22);
            Text(new Rect(r.x+566,r.y+4,61,46),enemy.StunRemaining>0?"✦":enemy.Windup>0?"!":best==Selected?"+":"",30);
            Text(new Rect(r.x,r.y+51,640,34),$"{Mathf.CeilToInt(100*ratio)}%",21);
        }

        void DrawMap()
        {
            var r=Map;

            var area=new Rect(r.x+24,r.y+20,253,227);
            if(coverage>0)
            {
                var shift=(game.Position-center)/coverage;
                float span=Span/coverage;
                GUI.DrawTextureWithTexCoords(area,atlas,new Rect(.5f+shift.x-span*.5f,.5f+shift.z-span*.444f,span,span*.888f));
            }
            foreach(var e in game.Enemies)
            {
                if(e.Health<=0) continue;
                var d=e.Position-game.Position;
                var p=area.center+new Vector2(d.x,-d.z)*area.width/Span;
                if(Mathf.Abs(p.x-area.center.x)>115 || Mathf.Abs(p.y-area.center.y)>101) continue;
                bool chest=e.Camp!=null && e.Role==Raider.Chest;
                Region(compass,new Rect(p.x-8,p.y-8,16,16),chest?1467:1361,chest?265:219,chest?40:20,chest?40:20);
            }
            var matrix=GUI.matrix;
            Vector3 pivot=area.center;
            float angle=Mathf.Atan2(game.Facing.x,game.Facing.z)*Mathf.Rad2Deg-30;
            GUI.matrix=matrix*Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.Euler(0,0,angle))*Matrix4x4.Translate(-pivot);
            Region(compass,new Rect(area.center.x-10,area.center.y-12,20,24),1307,382,37,44);
            GUI.matrix=matrix;
            Region(compass,r,101,91,668,684);
            Text(new Rect(r.x+17,r.y+262,196,31),valley?"CloudVale":"Arena",21);
        }
    }
}
