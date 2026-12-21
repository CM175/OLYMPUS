#if UNITY_EDITOR || STYX_TEST
using System;
using System.Collections.Generic;
using System.Numerics;

namespace OlympusDawn.Styx
{
    /// <summary>Deterministic checks runnable from Unity or any .NET test host.</summary>
    public static class StyxChecks
    {
        static void Require(bool condition,string message)
        {
            if (!condition) throw new InvalidOperationException("Styx: "+message);
        }

        static FerryRace Live()
        {
            var game=new FerryRace();
            game.Deploy();
            return game;
        }

        public static void Run()
        {
            var race=new FerryRace();
            race.Tick(100,5,0);
            Require(race.Clock==600 && race.Position==0,"draft time");
            race.Deploy();
            race.Tick(3,1,0);
            race.Tick(2,2,0);
            race.Tick(1,5,0);
            Require(Math.Abs(race.Position-6.8f)<.0001f,"escort bonus and cap");
            race.Tick(12,5,1);
            race.Tick(30,0,0);
            Require(Math.Abs(race.Position-6.8f)<.0001f,"contested and vacant");
            race.Tick(10,0,1);
            Require(race.Position<0,"reversal");
            Require(race.InRange(5,0,race.Position) && !race.InRange(5.01f,0,race.Position)
                && !race.InRange(0,3,race.Position) && !race.InRange(0,-2,race.Position),"ring bounds");
            race.Tick(60,0,1);
            race.Tick(60,5,0);
            Require(race.State==FerryRace.Phase.RedWin && race.Position==-28,"red gate latch");
            race=Live(); race.Tick(20,3,0);
            Require(race.State==FerryRace.Phase.BlueWin,"blue gate");
            race=Live(); race.Tick(3,0,1); race.Tick(597,0,0);
            Require(race.State==FerryRace.Phase.RedWin,"clock leader");
            race=Live(); race.Tick(4,1,0); race.Tick(596.5,1,1);
            Require(race.State==FerryRace.Phase.Overtime && race.Clock==59.5f,"clock split");
            race.Tick(3,0,0); race.Tick(.1,1,1); race.Tick(3,0,0);
            Require(!race.Finished && race.Fuse==1,"overtime re-entry");
            race.Tick(1,0,0);
            Require(race.State==FerryRace.Phase.BlueWin,"grace expires");
            race=Live(); race.Tick(1,1,0); race.Tick(599,1,1); race.Tick(2,0,1);
            Require(race.State==FerryRace.Phase.RedWin,"overtime comeback");
            race=Live(); race.Tick(660,1,1);
            Require(race.State==FerryRace.Phase.Draw,"bounded draw");
            race=Live(); race.Tick(600,0,0); race.Tick(.02,1,0);
            Require(race.State==FerryRace.Phase.BlueWin,"tie breaker");
            race=Live(); for(int i=0;i<1000;i++) race.Tick(.01,1,0);
            Require(Math.Abs(race.Position-10)<.0001,"step invariance");

            var map=new StyxPlan(); map.Arena();
            Require(new HashSet<Vector3>(map.Spawns).Count==10,"distinct spawns");
            foreach(var p in map.Spawns)
            {
                Require(map.Spawns.Contains(-p+Vector3.UnitY*(p.Y*2)),"team symmetry");
                Require(map.Solids.Exists(s=>s.Walk && Math.Abs(s.Center.X-p.X)<s.Size.X/2
                    && Math.Abs(s.Center.Z-p.Z)<s.Size.Z/2 && Math.Abs(s.Center.Y+s.Size.Y/2)<.01),"spawn floor");
                foreach(var s in map.Solids)
                    if(!s.Walk) Require(Math.Abs(s.Center.X-p.X)>s.Size.X/2+.6 ||
                        Math.Abs(s.Center.Z-p.Z)>s.Size.Z/2+.6,"spawn clearance");
            }
            foreach(var box in map.Solids)
            {
                Require(box.Size.X>0 && box.Size.Y>0 && box.Size.Z>0,"collider bounds");
                if(!box.Walk) Require(Math.Abs(box.Center.X)-box.Size.X/2>2.7 ||
                    Math.Abs(box.Center.Z)-box.Size.Z/2>FerryRace.Gate+2,"clear central lane");
            }
            var boat=new StyxPlan(); boat.Ferry();
            var aura=new StyxPlan(); aura.Aura();
            foreach(var shape in new[]{map,boat,aura})
            foreach(var set in shape.Faces.Values)
            {
                Require(set.Count>0 && set.Count%3==0,"triangle list");
                for(int i=0;i<set.Count;i+=3)
                    Require(Vector3.Cross(set[i+1]-set[i],set[i+2]-set[i]).LengthSquared()>1e-12f,
                        "degenerate triangle");
            }
        }
    }
}
#endif
