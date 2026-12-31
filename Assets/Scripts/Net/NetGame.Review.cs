#if ARENA_REVIEW
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Anathema.Net
{
    // A review player renders the real lobby without a server. Only the hover target is supplied.
    public partial class NetGame
    {
        CharacterSelectView.AbilityInfo reviewAbility;

        RenderTexture reviewTarget;
        object state;
        void RenderLobbyFrame()
        {
            var previous = RenderTexture.active;
            RenderTexture.active = reviewTarget;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, 1920, 1080, 0);
            GL.Clear(true,true,Color.black);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            if (state == null) state = System.Activator.CreateInstance(typeof(GUIUtility).Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            typeof(GUIUtility).GetMethod("BeginContainer", flags).Invoke(null, new[] { state });
            Event.current = new Event { type = EventType.Repaint, mousePosition = new Vector2(-1,-1) };
            typeof(GUIUtility).GetMethod("BeginGUI",flags).Invoke(null,new object[]{0, GetEntityId(),0});
            GUI.matrix = Matrix4x4.identity;
            BuildStyles();
            uiScale = 1;
            DrawLobby(1920,1080);
            typeof(GUIUtility).GetMethod("EndGUI",flags).Invoke(null,new object[]{0});
            typeof(GUIUtility).GetMethod("EndContainer",flags).Invoke(null,null);
            GL.PopMatrix();
            RenderTexture.active = previous;
        }

        IEnumerator CaptureTooltips()
        {
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            Application.runInBackground = true;
            reviewTarget = new RenderTexture(1920, 1080, 24);
            reviewTarget.Create();
            phase = Phase.Lobby;
            Debug.Log($"Review starting at {Screen.width}x{Screen.height} / {Application.isFocused}");
            for (int i = 0; i < CharacterSelectView.Roster.Length; i++)
            {
                myCharacter = i;
                var hero = CharacterSelectView.Roster[i];
                string folder = Path.Combine(Application.dataPath, "../../Tooltips", hero.name);
                Directory.CreateDirectory(folder);
                var list = new List<CharacterSelectView.AbilityInfo>(hero.abilities);
                if (hero.passive != null) list.Add(hero.passive);
                if (hero.talentAbilities != null) list.AddRange(hero.talentAbilities);
                int slot = 0;
                yield return null;
                foreach (var ability in list)
                {
                    reviewAbility = ability;
                    yield return null;
                    try { RenderLobbyFrame(); }
                    catch (System.Exception err) { Debug.LogException(err); Application.Quit(1); yield break; }
                    var previous = RenderTexture.active;
                    RenderTexture.active = reviewTarget;
                    var frame = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                    frame.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    frame.Apply();
                    RenderTexture.active = previous;
                    File.WriteAllBytes(Path.Combine(folder, $"{++slot:00} {ability.name}.png"), frame.EncodeToPNG());
                    Destroy(frame);
                }
                Debug.Log($"Captured {hero.name} ({slot} tooltips)");
            }
            reviewTarget.Release();
            Application.Quit();
        }
    }
}
#endif
