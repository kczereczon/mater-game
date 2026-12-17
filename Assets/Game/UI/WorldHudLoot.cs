using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mater
{
    public sealed partial class WorldHud
    {
        public int Pickup { get; private set; }
        readonly List<(Rect rect,GroundLoot drop)> lootLabels=new();
        readonly List<Transform> coins=new(), pouches=new();
        GameObject goldModel, pouchModel;
        float nextPickup, collectedUntil;
        string collectedLabel;
        GroundLoot hoveredLoot;
        GUIStyle lootStyle;

        void LootText(Rect rect,string value,int size,Color color,bool bold=false)
        {
            lootStyle??=new GUIStyle(style);
            lootStyle.fontSize=size;
            lootStyle.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            lootStyle.normal.textColor=color;
            lootStyle.Draw(rect,new GUIContent(value),false,false,false,false);
        }

        void BindLoot(IGameServer server)
        {
            if(game!=null) game.Collected-=OnCollected;
            server.Collected+=OnCollected;
            lootLabels.Clear();
            hoveredLoot=null;
            Pickup=0;
            collectedUntil=nextPickup=0;
            if(!goldModel) goldModel=Resources.Load<GameObject>("Loot/Gold");
            if(!pouchModel) pouchModel=Resources.Load<GameObject>("Loot/Pouch");
        }

        void OnCollected(GroundLoot drop)
        {
            collectedLabel="Zebrano  •  "+drop.Label;
            collectedUntil=Time.time+1.6f;
        }

        void ReadPickup(Keyboard keys,Gamepad pad)
        {
            Pickup=0;
            hoveredLoot=null;
            bool pressed=keys?.zKey.wasPressedThisFrame==true || pad?.leftStickButton.wasPressedThisFrame==true;
            bool held=keys?.zKey.isPressed==true || pad?.leftStickButton.isPressed==true;
            if(pressed || held && Time.time>=nextPickup)
            {
                Pickup=-1;
                nextPickup=Time.time+.17f;
            }
        }

        bool LootPointer(Vector2 point,bool clicked)
        {
            foreach(var entry in lootLabels)
            {
                if(!entry.rect.Contains(point)) continue;
                hoveredLoot=entry.drop;
                if(clicked) Pickup=entry.drop.Id;
                return true;
            }
            return false;
        }

        void RenderLoot()
        {
            int gold=0, items=0;
            for(int i=0;i<game.Drops.Count;i++)
            {
                var drop=game.Drops[i];
                if((drop.Position-game.Position).sqrMagnitude>45*45) continue;
                bool money=drop.Gold>0;
                var pool=money?coins:pouches;
                int index=money?gold++:items++;
                if(index==pool.Count) pool.Add(Instantiate(money?goldModel:pouchModel,transform).transform);
                var model=pool[index];
                if(!model.gameObject.activeSelf) model.gameObject.SetActive(true);
                float t=Mathf.Clamp01(drop.Age/.42f);
                var p=player.Ground(Vector3.Lerp(drop.Origin,drop.Position,t));
                p.y+=.045f+(1-t)*(.7f+2.7f*t);
                model.SetPositionAndRotation(p,Quaternion.Euler(0,drop.Id*137.5f+150*t,0));
            }
            for(int i=gold;i<coins.Count;i++) coins[i].gameObject.SetActive(false);
            for(int i=items;i<pouches.Count;i++) pouches[i].gameObject.SetActive(false);
        }

        void DrawLoot()
        {
            lootLabels.Clear();
            for(int i=0;i<game.Drops.Count;i++)
            {
                var drop=game.Drops[i];
                if((drop.Position-game.Position).sqrMagnitude>20*20) continue;
                var p=player.view.WorldToScreenPoint(player.Ground(drop.Position)+Vector3.up*.48f);
                if(p.z<=0 || p.x<0 || p.x>Screen.width || p.y<0 || p.y>Screen.height) continue;
                var rect=new Rect(Mathf.Clamp(p.x/Scale-106,4,W-216),H-p.y/Scale-54,212,54);
                if(rect.yMax>Bar.y) continue;
                // Separate projected labels so every visible row has a unique click target.
                for(int j=0;j<lootLabels.Count;j++)
                {
                    if(!rect.Overlaps(lootLabels[j].rect)) continue;
                    rect.y=lootLabels[j].rect.y-rect.height-3;
                    j=-1;
                }
                if(rect.y<4 || Map.Overlaps(rect) || menu>=0 && Popup.Overlaps(rect)) continue;
                lootLabels.Add((rect,drop));
                bool hover=drop==hoveredLoot;
                var tint=drop.Gold>0?new Color(1,.79f,.25f):new Color(.56f,1,.85f);
                Box(rect,new Color(.035f,.025f,.02f,hover?.95f:.76f));
                Box(new Rect(rect.x,rect.y,3,rect.height),tint);
                if(hover) Box(new Rect(rect.x,rect.yMax-2,rect.width,2),tint);
                LootText(new Rect(rect.x,rect.y,rect.width,29),drop.Label,22,tint,hover);
                LootText(new Rect(rect.x,rect.y+27,rect.width,24),"Właściciel: "+drop.Owner,17,Ivory);
            }
            if(hoveredLoot!=null && hoveredLoot.Item!=null)
            {
                var tip=new Rect(W/2-360,Bar.y-108,720,42);
                Box(tip,new Color(.04f,.03f,.02f,.9f));
                LootText(tip,hoveredLoot.Item.description,20,Ivory);
            }
            if(Time.time<collectedUntil)
                Text(new Rect(Bar.x,Bar.y-48,390,40),collectedLabel,23);
        }
    }
}
