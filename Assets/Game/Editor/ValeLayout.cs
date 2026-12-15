using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Mater
{
    internal sealed class ValeLayout
    {
        public const int Grid = 1024;
        public const float Sea = 18;
        public static readonly Vector2[] Camps = {
            new(-567, 430), new(-106, 500), new(394, 552), new(538, 117),
            new(524, -390), new(-56, -532), new(-560, -204)
        };
        public static readonly Vector2[] Sanctums = {
            new(-553,-548), new(139,579), new(590,363), new(238,-426)
        };
        public enum Zone { Town, Meadow, Forest, Ridge, Camp, Ruin, Water }
        public readonly Zone[,] zones = new Zone[Grid, Grid];
        public readonly float[,] roads = new float[Grid, Grid];
        public readonly float[,] heights = new float[2049,2049];
        public readonly int[] totals = new int[7];

        public static float Coord(int i) => (i + .5f) * 1.5f - 768;
        public static int Cell(float x) => Clamp((int)((x + 768) / 1.5f),0,Grid-1);
        static float Smooth(float a, float b, float v) => SmoothStep(0,1,InverseLerp(a,b,v));
        static float Noise(float x, float z, float size) => PerlinNoise(35+x/size,42+z/size);
        static float River(float z) => -351 + 39*Sin(z*.012f) + 18*Sin(z*.026f);
        static float Water(float x,float z)
        {
            float river = Abs(x-River(z))-30.5f;
            float lake = new Vector2((x+353)*.83f,z-227).magnitude-145;
            float pool = new Vector2((x-316)*.81f,z+193).magnitude-99;
            return Min(river,Min(lake,pool)) + 15*(Noise(x,z,54)-.5f);
        }

        void Trail(params Vector2[] nodes)
        {
            for (int k=1;k<nodes.Length;k++)
            {
                var a=nodes[k-1];
                var b=nodes[k];
                var d=b-a;
                for(int j=Cell(Min(a.y,b.y)-16);j<=Cell(Max(a.y,b.y)+16);j++)
                for(int i=Cell(Min(a.x,b.x)-16);i<=Cell(Max(a.x,b.x)+16);i++)
                {
                    var p=new Vector2(Coord(i),Coord(j))-a;
                    roads[j,i]=Min(roads[j,i],(p-d*Clamp01(Vector2.Dot(p,d)/d.sqrMagnitude)).magnitude);
                }
            }
        }

        static float Nearest(Vector2 p,Vector2[] points)
        {
            float best=float.MaxValue;
            foreach(var q in points) best=Min(best,(q-p).sqrMagnitude);
            return Sqrt(best);
        }

        public ValeLayout()
        {
            for(int j=0;j<Grid;j++)
            for(int i=0;i<Grid;i++) roads[j,i]=100;
            var north=new Vector2(0,200);
            var west=new Vector2(-190,0);
            var east=new Vector2(190,0);
            var south=new Vector2(0,-200);
            Trail(west,east);
            Trail(north,south);
            foreach(float side in new[]{-1f,1f})
                Trail(new(0,47),new(side*13,57),new(side*16,80),new(0,94));
            Trail(west,new(-480,0),Camps[6],Sanctums[0],new(-210,-548),Camps[5],Sanctums[3],Camps[4]);
            Trail(new(-480,0),new(-615,195),Camps[0],new(-475,495),Camps[1],Sanctums[1],Camps[2],Sanctums[2],Camps[3]);
            Trail(Camps[1],new(-43,330),north,new(189,326),Camps[2]);
            Trail(north,new(145,164),east,new(355,51),Camps[3],new(488,-138),Camps[4]);
            Trail(east,new(184,-153),south,new(-78,-348),Camps[5]);
            Trail(south,Sanctums[3]);
            Trail(south,new(-178,-150),west,new(-139,151),north);
            Trail(new(-178,-150),new(-274,-236),Camps[6]);
            Trail(new(-78,-348),new(-210,-548));
            Trail(new(189,326),new(405,278),Sanctums[2]);
            for(int j=0;j<=2048;j++)
            for(int i=0;i<=2048;i++)
            {
                float x=i*.75f-768,z=j*.75f-768;
                float r=Sqrt(x*x+z*z);
                float edge=Max(Abs(x),Abs(z));
                float ridge=Smooth(626,766,edge+75*(Noise(x,z,95)-.5f));
                float hills=Noise(x,z,122)*14 + Noise(x,z,42)*3;
                float h=23+Smooth(104,246,r)*hills+ridge*(50+70*Noise(x,z,60));
                float shore=Water(x,z);
                h=Lerp(Sea-4, h, Smooth(-18,37,shore));
                // Four causeways stay above the flood line.
                if (shore<38)
                {
                    float crossing=Min(Abs(z),Min(Abs(z-495),Min(Abs(z+548),Abs(z+236-(x+274)*32/(-286)))));
                    h=Max(h, Sea-4+5.25f*Smooth(12,4,crossing));
                }
                if(x>48 && x<96 && z>6 && z<93)
                {
                    float d=new Vector2((x-72)+3*Sin(z*.14f),(z-46)*.53f).magnitude;
                    h=Lerp(16,23,Smooth(8,19,d));
                }
                heights[j,i]=h/150;
            }
            foreach(var p in Camps) Level(p,35);
            foreach(var p in Sanctums) Level(p,46);
            Classify();
        }

        void Level(Vector2 center,float radius)
        {
            int u=RoundToInt((center.x+768)/.75f),v=RoundToInt((center.y+768)/.75f);
            float floor=heights[v,u];
            for(int j=v-104;j<=v+104;j++)
            for(int i=u-104;i<=u+104;i++)
            {
                float d=new Vector2(i-u,j-v).magnitude*.75f;
                heights[j,i]=Lerp(floor,heights[j,i],Smooth(radius,radius+30,d));
            }
        }

        void Classify()
        {
            var forestScores=new System.Collections.Generic.List<float>();
            for(int j=0;j<Grid;j++)
            for(int i=0;i<Grid;i++)
            {
                float x=Coord(i),z=Coord(j);
                var p=new Vector2(x,z);
                float edge=Max(Abs(x),Abs(z));
                Zone zone;
                if(heights[j*2+1,i*2+1]*150<Sea) zone=Zone.Water;
                else if(p.magnitude<245) zone=Zone.Town;
                else if(edge+50*(Noise(x,z,95)-.5f)>703) zone=Zone.Ridge;
                else if(Nearest(p,Camps)<113.5f) zone=Zone.Camp;
                else if(Nearest(p,Sanctums)<137.6f) zone=Zone.Ruin;
                else
                {
                    zone=Zone.Meadow;
                    forestScores.Add(ForestScore(x,z));
                }
                zones[j,i]=zone;
            }
            forestScores.Sort();
            float cut=forestScores[forestScores.Count-Grid*Grid/4];
            for(int j=0;j<Grid;j++)
            for(int i=0;i<Grid;i++)
            {
                if(zones[j,i]==Zone.Meadow && ForestScore(Coord(i),Coord(j))>=cut)
                    zones[j,i]=Zone.Forest;
                totals[(int)zones[j,i]]++;
            }
        }
        static float ForestScore(float x,float z) =>
            Noise(x,z,176)+.34f*Noise(x,z,55)+.23f*Smooth(255,450,Sqrt(x*x+z*z));

        public float[,,] Paint()
        {
            var pixels=new float[Grid,Grid,8];
            for(int j=0;j<Grid;j++)
            for(int i=0;i<Grid;i++)
            {
                float x=Coord(i),z=Coord(j);
                var p=new Vector2(x,z);
                var zone=zones[j,i];
                float noise=Noise(x,z,13);
                float h=heights[j*2+1,i*2+1]*150;
                float radius=p.magnitude;
                float block=Max(Abs(x),Abs(z));
                float path=roads[j,i];
                if(block<100) path=Min(path,Min(Abs(Abs(x)-47),Abs(Abs(z)-47)));
                if(radius<225) path=Min(path,Abs(radius-176));
                if(x>50 && z>9 && z<88) path=Min(path,Abs(x-91));
                if(x< -49 && x> -89 && z< -6 && z> -89) path=Min(path,Abs(x+73));
                float road=Smooth(6,3,path+noise*1.6f);
                float plaza=Max(Smooth(29,25,radius),Smooth(13,9,new Vector2(x,z-68).magnitude));
                plaza=Max(plaza,Smooth(17,12,new Vector2(x+72,z+25).magnitude));
                float dirt=zone==Zone.Camp?Smooth(45,24,Nearest(p,Camps)+noise*5):0;
                float rubble=zone==Zone.Ruin?Smooth(48,22,Nearest(p,Sanctums)+noise*6):0;
                float stone=Max(plaza,Max(road*Smooth(114,91,block),rubble));
                float sand=Smooth(Sea+3,Sea,h);
                float cliff=Smooth(39,59,h);
                float trees=zone==Zone.Forest?.9f:zone==Zone.Camp?.32f:0;
                float left=1;
                void Coat(int channel,float amount)
                {
                    pixels[j,i,channel]=left*amount;
                    left*=1-amount;
                }
                Coat(6,sand);
                Coat(7,cliff);
                Coat(5,Smooth(17,15,radius));
                Coat(4,stone);
                Coat(3,Max(road,dirt));
                Coat(2,trees);
                Coat(1,Clamp01(.22f+noise*.52f+.22f*Sin(.12f*x+.07f*z)));
                pixels[j,i,0]=left;
            }
            return pixels;
        }
    }
}
