using System.Collections.Generic;
using UnityEngine;

namespace OlympusDawn
{
    /// <summary>Camera-only weapon socket. Reads primary attack timing without creating casts.</summary>
    public sealed class DawnRelic : MonoBehaviour
    {
        readonly List<Mesh> meshes = new List<Mesh>();
        Hero hero;
        Camera eyes;
        Vector3 previous;
        float stride, movement, castAt=-10, turn, previousYaw;
        int gesture;
        float raised;
        internal bool Shows(Hero current)=>hero==current;
        internal void Gesture(int slot) { castAt=Time.time; gesture=slot; }
        internal void Equip(DawnStage stage, Hero current, Camera camera)
        {
            hero=current; eyes=camera;
            previous=eyes.transform.position;
            previousYaw=eyes.transform.eulerAngles.y;
            var geometry=new Sculpture();
            geometry.Weapon(hero.heroName);
            stage.Upload(geometry,transform,meshes,false);
        }
        void LateUpdate()
        {
            if(!hero || !eyes) { Destroy(gameObject); return; }
            float dt=Time.deltaTime;
            Vector3 now=eyes.transform.position;
            float speed=Vector3.ProjectOnPlane(now-previous,Vector3.up).magnitude/Mathf.Max(.001f,dt);
            previous=now;
            movement=Mathf.MoveTowards(movement,Mathf.Clamp01(speed*.2f),dt*7);
            stride+=dt*movement*10f;
            var attack=hero.primaryAttack;
            float pulse=attack ? Mathf.Clamp01(1f-(Time.time-attack.lastUsedTime)/.19f) : 0;
            float strike=Mathf.Sin(pulse*Mathf.PI);
            float yaw=eyes.transform.eulerAngles.y;
            float rate=Mathf.DeltaAngle(previousYaw,yaw)/Mathf.Max(.001f,dt);
            turn=Mathf.Lerp(turn,Mathf.Clamp(rate*.006f,-1,1),1-Mathf.Exp(-dt*11));
            previousYaw=yaw;
            float cast=Mathf.Sin(Mathf.PI*Mathf.Clamp01((Time.time-castAt)/(gesture==4?.59f:.32f)));
            bool bow=hero.heroName=="Artemis" || hero.heroName=="Apollo";
            float sweep=hero.heroName=="Minotaur" || hero.heroName=="Hermes" ? 1:0;
            float aspect=Mathf.Clamp(eyes.aspect/(16f/9),.64f,1);
            float fov=Mathf.Clamp(Mathf.Tan(eyes.fieldOfView*.5f*Mathf.Deg2Rad)/.57735f,.66f,1.4f);
            transform.localScale=new Vector3(aspect*fov,fov,1f)*.68f;
            transform.localPosition=new Vector3(Mathf.Sin(stride)*movement*.008f-.009f*turn-.041f*strike*sweep,
                .002f*Mathf.Sin(Time.time*2)+movement*.005f*Mathf.Cos(stride*2)-.024f*cast,
                (bow?-.025f:.043f)*strike-.017f*cast);
            bool guarding=hero.mobilityAbility is HoplonGuard && hero.mobilityAbility.isExecuting;
            raised=Mathf.MoveTowards(raised,guarding?1:0,dt*8);
            transform.localPosition+=new Vector3(.052f*aspect,.072f,0)*raised*fov;
            transform.localRotation=Quaternion.Euler(-5*strike+cast*(gesture==3?16:-9),-10*sweep*strike-2*turn,
                -4*strike-13*sweep*strike+turn*3+cast*(gesture==2?-14:11));
        }
        void OnDestroy()
        {
            foreach(var mesh in meshes) if(mesh) Destroy(mesh);
        }
    }
}
