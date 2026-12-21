using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using OlympusDawn.Editor;

namespace OlympusDawn.Styx
{
    /// <summary>Launch the variant using the existing scene without saving a second copy.</summary>
    public static class StyxTools
    {
        [MenuItem("Olympus/Styx/Play Charon's Crossing")]
        public static void Play()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            Verify();
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(DawnStage.ArenaPath,OpenSceneMode.Single);
            SessionState.SetBool(StyxVoyage.LaunchKey,true);
            EditorApplication.isPlaying=true;
        }

        [MenuItem("Olympus/Styx/Run Checks")]
        public static void Verify()
        {
            DawnTools.Verify();
            foreach(var path in new[]{"Styx/Eclipse","Styx/River"})
            {
                var shader=Resources.Load<Shader>(path);
                if(!shader || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("Styx shader missing or invalid: "+path);
            }
            StyxChecks.Run();
            Debug.Log("Styx asset, geometry and ferry checks passed. Play will validate all spawn paths.");
        }
    }
}
