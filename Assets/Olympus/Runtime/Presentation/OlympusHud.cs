using UnityEngine;

namespace Olympus
{
    /// <summary>Immediate-mode HUD bound to the current battle. Layout uses a 1280 x 720 safe area.</summary>
    internal sealed class OlympusHud
    {
        static readonly Color Ink = new Color(.025f, .058f, .108f, .93f);
        static readonly Color Glass = new Color(.045f, .094f, .15f, .87f);
        static readonly Color Gold = new Color(1, .81f, .46f);
        static readonly Color Blue = new Color(.24f, .87f, 1);
        static readonly Color Red = new Color(1, .39f, .34f);
        static readonly Color Ivory = new Color(1, .968f, .88f);
        static readonly Color Gray = new Color(.69f, .79f, .86f);
        static readonly Color Green = new Color(.37f, 1, .68f);
        static readonly string[] Keys = { "LMB", "SHIFT", "E / RMB", "F", "Q" };
        GUIStyle text, button;
        float scale, marginX, marginY;

        public void Draw(OlympusGame game)
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), clipping = TextClipping.Clip };
                button = new GUIStyle(GUIStyle.none);
            }
            scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0) return;
            marginX = (Screen.width / scale - 1280) * .5f;
            marginY = (Screen.height / scale - 720) * .5f;
            var prior = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(marginX * scale, marginY * scale, 0), Quaternion.identity,
                new Vector3(scale, scale, 1));
            if (game.Model == null) Draft(game);
            else if (game.Finished || game.Paused) Overlay(game);
            else Match(game);
            GUI.matrix = prior;
        }
        void Label(float x, float y, float w, float h, string value, int size, Color color,
                   bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            text.fontSize = size; text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.normal.textColor = color; text.alignment = anchor;
            GUI.Label(new Rect(x, y, w, h), value, text);
        }
        void Center(float x, float y, float w, float h, string value, int size, Color color, bool bold = false) =>
            Label(x, y, w, h, value, size, color, bold, TextAnchor.MiddleCenter);
        static void Box(float x, float y, float w, float h, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = previous;
        }
        void Veil(float opacity) => Box(-marginX, -marginY, 1280 + 2 * marginX, 720 + 2 * marginY,
                                         new Color(.013f, .03f, .07f, opacity));
        bool Press(float x, float y, float w, float h, string value, bool main = false)
        {
            Rect r = new Rect(x, y, w, h);
            bool over = r.Contains(Event.current.mousePosition);
            Box(x, y, w, h, main ? over ? Ivory : Gold : over ? Glass : Ink);
            Center(x, y, w, h, value, 16, main ? Ink : Ivory, true);
            return GUI.Button(r, GUIContent.none, button);
        }
        void Draft(OlympusGame g)
        {
            Veil(.14f);
            Box(-marginX, -marginY, 466 + marginX, 720 + 2 * marginY, Ink);
            Box(465, -marginY, 2, 720 + 2 * marginY, Gold);
            Label(50, 43, 384, 23, "M O U N T    O L Y M P U S      /      5  v  5", 14, Gold, true);
            Label(45, 70, 402, 79, "OLYMPUS", 68, Ivory, true);
            Label(51, 154, 390, 30, "CAPTURE THE TEMPLE", 21, Blue, true);
            Label(51, 193, 375, 22, "Hold the seal. Drive the other team off the point.", 15, Gray);
            int index = 0;
            foreach (var candidate in g.Arena.catalog.heroes)
            {
                if (!candidate.playable) continue;
                int y = 248 + index++ * 66;
                bool chosen = g.Choice == candidate;
                var row = new Rect(51, y, 365, 56);
                Box(51, y, 365, 56, chosen ? Gold : row.Contains(Event.current.mousePosition) ? Glass : new Color(.1f,.17f,.24f));
                Label(70, y, 173, 56, candidate.god.ToString().ToUpperInvariant(), 22, chosen ? Ink : Ivory, true);
                Label(246, y, 153, 56, candidate.role.ToString().ToUpperInvariant(), 13, chosen ? Ink : Gray, true, TextAnchor.MiddleRight);
                if (GUI.Button(row, GUIContent.none, button)) g.Choice = candidate;
            }
            string variant = g.Drill == 0 ? "STANDARD   /   9 BOTS" : "DRILL   /   " + g.Arena.catalog.synergies[g.Drill - 1].title.ToUpperInvariant();
            if (Press(51, 536, 365, 43, variant + "     >")) g.Drill = (g.Drill + 1) % (g.Arena.catalog.synergies.Length + 1);
            if (Press(51, 601, 365, 62, "ENTER THE ARENA     [ENTER]", true)) g.Enter();
            var h = g.Choice;
            Box(725, 209, 506, 454, Ink);
            Box(725, 209, 506, 3, Gold);
            Label(750, 229, 290, 47, h.god.ToString().ToUpperInvariant(), 36, Ivory, true);
            Label(1047, 233, 155, 39, h.health + "  HP", 22, Blue, true, TextAnchor.MiddleRight);
            int line = 288;
            for (int i = 0; i < 5; i++)
            {
                var a = h.At((ActionSlot)i);
                if (!a) continue;
                SkillRow(line, Keys[i], a.title, a.hint); line += 54;
            }
            SkillRow(line, "PASSIVE", h.passive.title, h.passive.hint);
            Label(752, 620, 460, 23, "WASD   Move      SPACE   Jump      TAB   Teams      ESC   Pause", 14, Gray);
        }
        void SkillRow(int y, string key, string title, string hint)
        {
            Label(752, y, 73, 28, key, 13, Gold, true);
            Label(832, y, 369, 26, title, 18, Ivory, true);
            Label(832, y + 24, 383, 21, hint, 14, Gray);
        }
        void Overlay(OlympusGame g)
        {
            Veil(.66f);
            var m = g.Model.Match;
            string heading = !g.Finished ? "PAUSED" : m.Winner == Team.None ? "DRAW" :
                m.Winner == Team.Azure ? "VICTORY" : "DEFEAT";
            Center(300, 33, 680, 71, heading, 51, Ivory, true);
            Center(300, 109, 680, 29, $"{m.Score(Team.Azure):0.0}    /    {m.Score(Team.Ember):0.0}", 23, Gold);
            Teams(g.Model);
            if (Press(363, 585, 267, 57, g.Finished ? "PLAY AGAIN" : "RESUME", true))
            {
                if (g.Finished) g.Enter(); else g.Pause(false);
            }
            if (Press(650, 585, 267, 57, "HERO SELECT")) g.Exit();
        }

        void Teams(Battle b)
        {
            for (int i = 0; i < 2; i++)
            {
                int x = 84 + 566 * i;
                Box(x, 192, 546, 316, Ink);
                Color color = i == 0 ? Blue : Red;
                Box(x, 192, 546, 4, color);
                Label(x + 22, 202, 200, 34, i == 0 ? "AZURE" : "EMBER", 18, color, true);
                string[] headings = { "K", "D", "DMG", "HEAL" };
                for (int j = 0; j < 4; j++) Center(x + 229 + j * 75, 202, 75, 34, headings[j], 14, Gray, true);
                for (int j = 0; j < 5; j++)
                {
                    var h = b.Heroes[i * 5 + j];
                    int y = 245 + j * 50;
                    if (h == b.Player) Box(x + 9, y, 528, 44, Glass);
                    Color c = h.Alive ? Ivory : Gray;
                    Label(x + 22, y, 200, 44, (h == b.Player ? "YOU   /   " : "") + h.God.ToString().ToUpperInvariant(), 16, c, true);
                    Center(x + 229, y, 75, 44, h.Kills.ToString(), 16, c);
                    Center(x + 304, y, 75, 44, h.Deaths.ToString(), 16, c);
                    Center(x + 379, y, 75, 44, h.DamageDone.ToString("0"), 16, c);
                    Center(x + 454, y, 75, 44, h.HealingDone.ToString("0"), 16, c);
                }
            }
        }

        void Match(OlympusGame game)
        {
            var b = game.Model; var p = b.Player; var m = b.Match; var v = game.View;
            if (p.Alive)
            {
                if (v.HurtTime > 0) VeilDamage(v.HurtTime * 1.6f);
                if (v.HealTime > 0) Box(0, 712, 1280, 8, Green);
                WorldLabels(game);
                Crosshair(v);
            }
            Box(433, 19, 414, 64, Ink);
            Center(442, 22, 133, 43, m.Score(Team.Azure).ToString("0"), 30, Blue, true);
            Center(705, 22, 133, 43, m.Score(Team.Ember).ToString("0"), 30, Red, true);
            int sec = Mathf.CeilToInt(m.Remaining);
            Center(575, 21, 130, 28, $"{sec/60:00}:{sec%60:00}", 21, Ivory, true);
            Center(553, 49, 174, 17, m.Phase == MatchPhase.Overtime ? "OVERTIME" : "FIRST TO " + m.Target, 12, Gold, true);
            Box(446, 70, 388, 6, Glass);
            Box(640 + Mathf.Min(m.Progress, 0) * 194, 70, Mathf.Abs(m.Progress) * 194, 6, m.Progress > 0 ? Blue : Red);
            Box(639, 68, 2, 10, Ivory);
            string objective = m.Contested ? "CONTESTED" : m.Owner == Team.None ? "CAPTURE" :
                m.Owner == Team.Azure ? "DEFEND" : "RETAKE";
            Box(546, 84, 188, 28, Glass);
            Center(546, 84, 188, 28, objective + "   /   A", 14, Gold, true);
            if (v.FeedTime > 0)
            {
                Box(965, 23, 284, 33, Ink); Center(965, 23, 284, 33, v.Feed, 14, Ivory, true);
            }
            if (!p.Alive)
            {
                Box(428, 448, 424, 69, Ink);
                Center(428, 448, 424, 69, "RETURNING IN   " + Mathf.CeilToInt(p.Revival), 24, Gold, true);
            }
            Box(31, 592, 307, 100, Ink);
            Label(49, 602, 275, 25, p.God.ToString().ToUpperInvariant() + "    /    " + p.Kit.role.ToString().ToUpperInvariant(), 15, Gold, true);
            Label(49, 627, 274, 31, $"{Mathf.CeilToInt(p.Life.Health)} / {p.Life.Max}" +
                (p.Life.Barrier > 0 ? $"   + {Mathf.CeilToInt(p.Life.Barrier)}" : ""), 25, Ivory, true);
            Box(50, 665, 268, 10, Glass);
            Box(50, 665, 268 * p.Life.Health / p.Life.Max, 10, v.HealTime > 0 ? Green : Blue);
            Box(50, 679, 268 * Mathf.Min(1, p.Life.Barrier / p.Life.Max), 4, Gold);
            int row = 0;
            foreach (var s in b.Config.synergies)
                if (b.Synergies.Active(p.Team, s.effect))
                {
                    Box(31, 548 - row * 34, 307, 31, Ink);
                    Label(47, 548 - row++ * 34, 280, 31, "LINK    /    " + s.title.ToUpperInvariant(), 14, Gold, true);
                }
            for (int i = 0; i < (int)Status.Count; i++)
                if (p.Effects.Has((Status)i))
                {
                    Box(31, 548 - row * 34, 207, 31, Ink);
                    Label(47, 548 - row++ * 34, 180, 31, $"{(Status)i}    {p.Effects.Left((Status)i):0.0}s", 15, Ivory, true);
                }
            int right = 1249;
            for (int i = 4; i > 0; i--)
            {
                var slot = (ActionSlot)i;
                var state = p.Skills[slot];
                if (state == null) continue;
                int width = i == 4 ? 202 : 153;
                right -= width;
                Color c = !state.Ready ? Gray : i == 4 ? Gold : Blue;
                Box(right, 592, width, 100, Ink);
                float fill = i == 4 ? state.Energy / 100 : 1 - state.Remaining / state.Period;
                Box(right, 687, width * fill, 5, c);
                Center(right, 598, width, 21, Keys[i], 13, c, true);
                string readout = i == 4 && state.Energy < 100 ? $"{Mathf.FloorToInt(state.Energy)}%" :
                    !state.Ready ? $"{state.Remaining:0.0}s" : state.Capacity > 1 ? $"{state.Charges} / {state.Capacity}" : "READY";
                Center(right, 619, width, 34, readout, 21, c, true);
                Center(right, 654, width, 24, p.Kit.At(slot).title, 14, Ivory);
                right -= 7;
            }
            if (Input.GetKey(KeyCode.Tab)) Teams(b);
        }
        void WorldLabels(OlympusGame game)
        {
            var b = game.Model; var p = b.Player;
            foreach (var h in b.Heroes)
            {
                if (!h.Alive || h == p || (h.Team != p.Team && h.Effects.Has(Status.Veil))) continue;
                if (!Battle.Clear(p.Eye, h.Center)) continue;
                Vector3 screen = game.Arena.eyes.WorldToScreenPoint(h.Position + Vector3.up * 2.34f);
                if (screen.z < .2f) continue;
                float x = screen.x / scale - marginX, y = (Screen.height - screen.y) / scale - marginY;
                Color tint = h.Team == p.Team ? Blue : Red;
                Box(x - 45, y - 18, 90, 24, Glass);
                Center(x - 45, y - 18, 90, 18, h.God.ToString(), 12, Ivory, true);
                Box(x - 43, y, 86 * h.Life.Health / h.Life.Max, 4, tint);
            }
            if (!b.InZone(p))
            {
                var screen = game.Arena.eyes.WorldToScreenPoint(b.Point + Vector3.up * 3.35f);
                float x = screen.x / scale - marginX;
                float y = (Screen.height - screen.y) / scale - marginY;
                if (screen.z < 0) x = x < 640 ? 1226 : 54;
                x = Mathf.Clamp(x, 54, 1226); y = Mathf.Clamp(y, 145, 520);
                Box(x - 41, y - 14, 82, 28, Ink);
                Center(x - 41, y - 14, 82, 28, $"A   {Vector3.Distance(p.Position, b.Point):0}m", 14, Gold, true);
            }
        }
        void VeilDamage(float alpha)
        {
            Color hit = new Color(1, .13f, .08f, alpha);
            for (int i = 0; i < 6; i++)
            {
                Box(0, i * 7, 1280, 7, hit); Box(0, 713 - i * 7, 1280, 7, hit);
                Box(i * 7, 0, 7, 720, hit); Box(1273 - i * 7, 0, 7, 720, hit);
                hit.a *= .65f;
            }
        }
        void Crosshair(BattleView v)
        {
            Color c = v.HitTime > 0 ? Gold : Ivory;
            foreach (int s in new[] { -1, 1 })
            {
                Box(640 + 11 * s - 5, 358, 10, 4, Ink); Box(638, 360 + 11 * s - 5, 4, 10, Ink);
                Box(640 + 11 * s - 4, 359, 8, 2, c); Box(639, 360 + 11 * s - 4, 2, 8, c);
            }
            Box(638, 358, 4, 4, c);
            if (v.HitTime > 0) Center(653, 367, 53, 26, v.LastDamage.ToString("0"), 18, Gold, true);
        }
    }
}
