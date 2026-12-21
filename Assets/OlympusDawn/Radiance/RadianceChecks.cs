#if UNITY_EDITOR
using System;
using UnityEngine;

namespace OlympusDawn
{
    /// <summary>Validates resource paths and the imported binary payloads from both arena check menus.</summary>
    public static class RadianceChecks
    {
        public static void Verify()
        {
            if(!Resources.Load<Font>("Radiance/BarlowCondensed_700Bold"))
                throw new InvalidOperationException("Radiance display font is missing.");
            foreach(string name in new[]{"Portraits","Orrery","Aura","Sigils"})
            {
                var tex=Resources.Load<Texture2D>("Radiance/"+name);
                if(!tex || tex.width<128 || tex.height<128)
                    throw new InvalidOperationException("Invalid Radiance texture "+name);
            }
            int count=0;
            for(int i=0;i<8;i++)
            {
                string key=Pantheon.Key(i);
                var raw=Resources.Load<TextAsset>("Radiance/"+key);
                if(!raw) throw new InvalidOperationException("Missing hero mesh "+key);
                var parts=SculptData.Decode(raw.bytes);
                float lo=4,hi=-4;
                foreach(var piece in parts)
                {
                    count+=piece.triangles.Length/3;
                    foreach(var v in piece.vertices)
                    {
                        float y=piece.y+v.y/8192f;
                        lo=Mathf.Min(y,lo);
                        hi=Mathf.Max(y,hi);
                    }
                }
                if(lo<-.2f || lo>.2f || hi<1.95f || hi>2.7f)
                    throw new InvalidOperationException("Unexpected vertical bounds on "+key);
            }
            Debug.Log("Radiance verified 8 heroes and "+count+" triangles.");
        }
    }
}
#endif
