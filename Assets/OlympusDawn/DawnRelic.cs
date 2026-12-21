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
        float stride, movement;
        internal void Equip(DawnStage stage, Hero current, Camera camera)
        {
            hero=current; eyes=camera;
            previous=eyes.transform.position;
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
            float aspect=Mathf.Clamp(eyes.aspect/(16f/9),.64f,1);
            float fov=Mathf.Clamp(Mathf.Tan(eyes.fieldOfView*.5f*Mathf.Deg2Rad)/.57735f,.66f,1.4f);
            transform.localScale=new Vector3(aspect*fov,fov,1f)*.68f;
            transform.localPosition=new Vector3(Mathf.Sin(stride)*movement*.008f,
                .002f*Mathf.Sin(Time.time*2)+movement*.005f*Mathf.Cos(stride*2),.032f*strike);
            transform.localRotation=Quaternion.Euler(-5*strike,0,-4*strike);
        }
        void OnDestroy()
        {
            foreach(var mesh in meshes) if(mesh) Destroy(mesh);
        }
    }
}
