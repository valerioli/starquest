using UnityEngine;

namespace StarQuest
{
    // The desktop HUD's look: enamel-and-brass plates with soft shadows, period type, keycaps, icons and gentle
    // motion. Everything is laid out on a 900-unit-tall virtual screen and scaled, so it reads the same at 720p and
    // 1080p; every texture is generated at high resolution with anti-aliased edges so nothing goes blocky when scaled.
    internal static class MillHud
    {
        private const float Reference = 900f;
        public static float Scale => Mathf.Clamp(Screen.height / Reference, .72f, 2.4f);
        public static float Width => Screen.width / Scale;
        public static float Height => Screen.height / Scale;
        // Top of the caption band (Chinese dialogue captions sit below this line; nothing else may).
        public static float CaptionTop => Height * .835f;

        public static readonly Color Brass = new(.88f, .67f, .36f), BrassDim = new(.62f, .47f, .26f), Cream = new(1f, .94f, .81f),
            Ink = new(.92f, .9f, .85f), Muted = new(.72f, .74f, .7f), Teal = new(.6f, .85f, .79f), Enamel = new(.024f, .055f, .066f, .93f),
            Gold = new(1f, .8f, .42f);

        private const int Shadow = 14;                       // baked shadow margin around plates (texels)
        private static Texture2D panel, button, buttonHover, buttonPressed, pill, keycap, dot, ring, diamond, glow, chevron, band, rule;
        private static Font serif, sans;
        public static GUIStyle Card, Speaker, Title, Body, Hint, ChipText, ButtonText, ButtonStyle, HoverStyle, PressedStyle, ChipBox, Small,
            KeyText, Eyebrow, Banner, Numeral, PromptText, PromptCentred;
        private static float alpha = 1f;

        public static void Begin()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            alpha = 1f;
            if (Card != null && panel != null)
                return;
            serif = sans = MillChineseFont.Face;
            panel = Plate(new Color(.05f, .1f, .115f, .95f), new Color(.018f, .04f, .05f, .95f), new Color(.8f, .6f, .32f, .95f), new Color(1f, .86f, .58f, .22f), 12, .55f);
            button = Plate(new Color(.08f, .17f, .18f, .98f), new Color(.035f, .08f, .09f, .98f), Brass, new Color(1f, .88f, .62f, .4f), 10, .6f);
            buttonHover = Plate(new Color(.13f, .25f, .26f, .99f), new Color(.06f, .13f, .14f, .99f), Gold, new Color(1f, .92f, .7f, .6f), 10, .75f);
            buttonPressed = Plate(new Color(.03f, .07f, .08f, .99f), new Color(.05f, .11f, .12f, .99f), BrassDim, new Color(0, 0, 0, .3f), 10, .3f);
            pill = Plate(new Color(.035f, .06f, .07f, .82f), new Color(.02f, .035f, .04f, .82f), new Color(.8f, .6f, .32f, .55f), new Color(0, 0, 0, 0), 15, .4f);
            keycap = Keycap();
            dot = Disc(64, 0f);
            ring = Disc(128, .78f);
            diamond = Diamond(96);
            glow = Glow(128);
            chevron = Chevron(64);
            band = CaptionBand();
            rule = Rule(256);
            var shadowEdge = new RectOffset(Shadow, Shadow, Shadow - 3, Shadow + 3);
            Card = Box(panel, 12 + Shadow, shadowEdge);
            ButtonStyle = Box(button, 10 + Shadow, shadowEdge);
            HoverStyle = Box(buttonHover, 10 + Shadow, shadowEdge);
            PressedStyle = Box(buttonPressed, 10 + Shadow, shadowEdge);
            ChipBox = Box(pill, 15 + Shadow, shadowEdge);
            Speaker = Text(sans, 12, Brass, FontStyle.Bold);
            Eyebrow = Text(sans, 11, BrassDim, FontStyle.Bold);
            Title = Text(serif, 28, Cream, FontStyle.Bold);
            Banner = Text(serif, 30, Cream, FontStyle.Bold);
            Banner.alignment = TextAnchor.MiddleCenter;
            Banner.wordWrap = false;
            Numeral = Text(serif, 22, Cream, FontStyle.Bold);
            Numeral.wordWrap = false;
            Body = Text(sans, 16, Ink, FontStyle.Normal);
            Hint = Text(sans, 14, new Color(.78f, .84f, .8f), FontStyle.Normal);
            Hint.wordWrap = false;
            Small = Text(sans, 13, Muted, FontStyle.Normal);
            ChipText = Text(sans, 14, Cream, FontStyle.Bold);
            ChipText.alignment = TextAnchor.MiddleCenter;
            ChipText.wordWrap = false;
            PromptText = Text(sans, 17, Cream, FontStyle.Bold);
            PromptText.alignment = TextAnchor.MiddleLeft;
            PromptText.wordWrap = false;
            PromptCentred = new GUIStyle(PromptText) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
            KeyText = Text(sans, 13, new Color(.13f, .1f, .06f), FontStyle.Bold);
            KeyText.alignment = TextAnchor.MiddleCenter;
            KeyText.wordWrap = false;
            ButtonText = Text(serif, 21, Cream, FontStyle.Bold);
            ButtonText.alignment = TextAnchor.MiddleCenter;
            ButtonText.wordWrap = false;
            // Fill each font's glyph atlas up front at every size and style the HUD uses: a dynamic font that grows
            // its atlas mid-frame scrambles text already laid out in that frame.
            const string glyphs = " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,;:!?'\"-/()·…←→◀▶✦%&+#";
            foreach (var style in new[] { Card, Speaker, Eyebrow, Title, Banner, Numeral, Body, Hint, Small, ChipText, PromptText, KeyText, ButtonText })
                if (style.font != null) style.font.RequestCharactersInTexture(glyphs, style.fontSize, style.fontStyle);
        }

        public static void End()
        {
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
            alpha = 1f;
        }

        // A screen-space pointer (Input System, bottom-left origin) in HUD units (top-left origin).
        public static Vector2 Pointer(Vector2 screen) => new(screen.x / Scale, (Screen.height - screen.y) / Scale);

        // Everything drawn until the next call fades by this amount (for entrances, exits and toasts).
        public static void Fade(float a)
        {
            alpha = Mathf.Clamp01(a);
            GUI.color = new Color(1, 1, 1, alpha);
        }

        public static float Ease(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }

        private static GUIStyle Text(Font font, int size, Color color, FontStyle style) => new()
        {
            font = font, fontSize = size, fontStyle = style, wordWrap = true, richText = true,
            normal = { textColor = color }, alignment = TextAnchor.UpperLeft,
        };

        private static GUIStyle Box(Texture2D background, int border, RectOffset overflow) => new()
        {
            normal = { background = background }, border = new RectOffset(border, border, border, border), overflow = overflow,
        };

        // ---- Drawing helpers ----------------------------------------------------------------------------------------

        public static void Plate(Rect rect) => GUI.Box(rect, GUIContent.none, Card);

        public static void Accent(Rect rect, Color color) => Tint(Texture2D.whiteTexture, rect, color);

        public static void Tint(Texture texture, Rect rect, Color color)
        {
            Color old = GUI.color;
            color.a *= alpha;
            GUI.color = color;
            GUI.DrawTexture(rect, texture);
            GUI.color = old;
        }

        public static void Dot(Vector2 centre, float size, Color color) => Tint(dot, new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size), color);
        public static void Ring(Vector2 centre, float size, Color color) => Tint(ring, new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size), color);
        public static void Glow(Vector2 centre, float size, Color color) => Tint(glow, new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size), color);
        public static void Diamond(Vector2 centre, float size, Color color) => Tint(diamond, new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size), color);

        // A chevron pointing along an angle (degrees, 0 = right, clockwise on screen).
        public static void Chevron(Vector2 centre, float size, float angle, Color color)
        {
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, centre * Scale);
            Tint(chevron, new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size), color);
            GUI.matrix = matrix;
        }

        // A brass hairline that fades out at both ends, with a small diamond in the middle.
        public static void Divider(float x, float y, float width, bool ornament = true)
        {
            Tint(rule, new Rect(x, y, width, 1.5f), new Color(Brass.r, Brass.g, Brass.b, .7f));
            if (ornament)
                Diamond(new Vector2(x + width * .5f, y + .75f), 9, Brass);
        }

        // A smooth progress arc (0..1) drawn as overlapping anti-aliased dots.
        public static void Arc(Vector2 centre, float radius, float progress, float thickness, Color on, Color off)
        {
            int segments = Mathf.Max(24, Mathf.RoundToInt(radius * 2.2f));
            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)segments;
                float angle = t * Mathf.PI * 2 - Mathf.PI * .5f;
                Dot(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, thickness, t < progress ? on : off);
            }
        }

        // A 3D keycap with its legend; returns the width used.
        public static float Key(float x, float y, string key, float height = 24)
        {
            float w = Mathf.Max(height, KeyText.CalcSize(new GUIContent(key)).x + 14);
            var rect = new Rect(x, y, w, height);
            Tint(keycap, rect, Color.white);
            GUI.Label(new Rect(x, y - 1.5f, w, height), key, KeyText);
            return w;
        }

        // Text with a soft drop shadow (for anything drawn straight over the 3D view).
        public static void Shadowed(Rect rect, string text, GUIStyle style, float strength = .85f)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, strength);
            GUI.Label(new Rect(rect.x + 1.2f, rect.y + 1.6f, rect.width, rect.height), text, style);
            style.normal.textColor = old;
            GUI.Label(rect, text, style);
        }

        // Draws "KEY  label    KEY  label" as keycaps followed by their labels; returns the width used.
        public static float Chips(float x, float y, string action, float maxWidth)
        {
            float start = x;
            foreach (var group in action.Split(new[] { "    " }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int split = group.IndexOf("  ", System.StringComparison.Ordinal);
                string key = split > 0 ? group.Substring(0, split).Trim() : "";
                string label = split > 0 ? group.Substring(split).Trim() : group.Trim();
                foreach (var part in key.Split(new[] { " / " }, System.StringSplitOptions.RemoveEmptyEntries))
                    if (part.Length > 0) x += Key(x, y, part) + 5;
                if (key.Length > 0) x += 2;
                float lw = Hint.CalcSize(new GUIContent(label)).x;
                if (x + lw > start + maxWidth) lw = start + maxWidth - x;
                if (lw > 0) GUI.Label(new Rect(x, y + 3, lw + 4, 22), label, Hint);
                x += lw + 20;
            }
            return x - start;
        }

        public static float ChipsWidth(string action)
        {
            float w = 0;
            foreach (var group in action.Split(new[] { "    " }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int split = group.IndexOf("  ", System.StringComparison.Ordinal);
                string key = split > 0 ? group.Substring(0, split).Trim() : "";
                string label = split > 0 ? group.Substring(split).Trim() : group.Trim();
                foreach (var part in key.Split(new[] { " / " }, System.StringSplitOptions.RemoveEmptyEntries))
                    if (part.Length > 0) w += Mathf.Max(24, KeyText.CalcSize(new GUIContent(part)).x + 14) + 5;
                if (key.Length > 0) w += 2;
                w += Hint.CalcSize(new GUIContent(label)).x + 20;
            }
            return Mathf.Max(0, w - 20);
        }

        // A contextual prompt pill: keycap + verb, centred on x (used for "E  Inspect", "E  Talk to …").
        public static Rect Prompt(float centreX, float y, string key, string label)
        {
            float kw = Mathf.Max(28, KeyText.CalcSize(new GUIContent(key)).x + 16);
            float lw = PromptText.CalcSize(new GUIContent(label)).x;
            float w = 12 + kw + 12 + lw + 20;
            var rect = new Rect(centreX - w * .5f, y, w, 42);
            GUI.Box(rect, GUIContent.none, ChipBox);
            Key(rect.x + 12, rect.y + 7, key, 28);
            GUI.Label(new Rect(rect.x + 12 + kw + 12, rect.y, lw + 8, rect.height), label, PromptText);
            return rect;
        }

        // The caption backdrop: a soft dark band that fades out at its edges (screen pixels, no HUD matrix).
        public static void CaptionBackdrop(Rect screenRect)
        {
            if (band == null)
            {
                var matrix = GUI.matrix;
                Begin();
                GUI.matrix = matrix;
            }
            GUI.DrawTexture(screenRect, band);
        }

        // A plaque button: returns its state for the caller's own pointer handling (IMGUI clicks are not used,
        // because the player runs on the Input System only).
        public static void Button(Rect rect, string label, string key, bool hover, bool pressed)
        {
            if (hover && !pressed)
                Glow(rect.center, rect.width * 1.2f, new Color(1f, .78f, .4f, .12f));
            GUI.Box(rect, GUIContent.none, pressed ? PressedStyle : hover ? HoverStyle : ButtonStyle);
            float kw = key.Length > 0 ? Mathf.Max(26, KeyText.CalcSize(new GUIContent(key)).x + 14) : 0;
            var text = new Rect(rect.x + 14, rect.y + (pressed ? 2 : 0), rect.width - 28 - (kw > 0 ? kw + 8 : 0), rect.height);
            GUI.Label(text, label, ButtonText);
            if (kw > 0)
                Key(rect.xMax - kw - 16, rect.y + rect.height * .5f - 13 + (pressed ? 2 : 0), key, 26);
        }

        // ---- Generated textures ---------------------------------------------------------------------------------------

        private static Texture2D New(int w, int h) => new(w, h, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, hideFlags = HideFlags.DontSave,
        };

        // Signed distance to a rounded rectangle centred at the origin.
        private static float RoundRect(Vector2 p, Vector2 half, float radius)
        {
            Vector2 q = new(Mathf.Abs(p.x) - half.x + radius, Mathf.Abs(p.y) - half.y + radius);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - radius;
        }

        private static Color Over(Color under, Color over)
        {
            float a = over.a + under.a * (1 - over.a);
            if (a < 1e-5f) return new Color(0, 0, 0, 0);
            Color c = (over * over.a + under * under.a * (1 - over.a)) / a;
            c.a = a;
            return c;
        }

        // An enamel plate: vertical gradient, a fine brass edge, an inner rule, a top sheen and a soft drop shadow in
        // the margin around it.
        private static Texture2D Plate(Color top, Color bottom, Color edge, Color inner, float radius, float shadow)
        {
            const int size = 96;
            var texture = New(size, size);
            var pixels = new Color[size * size];
            Vector2 half = new(size * .5f - Shadow, size * .5f - Shadow);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new(x + .5f - size * .5f, y + .5f - size * .5f);
                    float d = RoundRect(p, half, radius);
                    float ds = RoundRect(p + new Vector2(0, 3f), half, radius);
                    Color c = new(0, 0, 0, shadow * Mathf.Pow(Mathf.Clamp01(1f - ds / Shadow), 2.2f));
                    float cover = Mathf.Clamp01(.5f - d);
                    if (cover > 0)
                    {
                        float v = Mathf.InverseLerp(Shadow, size - Shadow, y);
                        Color body = Color.Lerp(bottom, top, v);
                        body = Color.Lerp(body, new Color(1, .95f, .85f, body.a), Mathf.Clamp01(1f - (size - Shadow - y) / 10f) * .05f);
                        float e = Mathf.Clamp01(1f - Mathf.Abs(d + .9f) / 1.1f);
                        body = Color.Lerp(body, new Color(edge.r, edge.g, edge.b, body.a), e * edge.a);
                        float i = Mathf.Clamp01(1f - Mathf.Abs(d + 5f) / .8f) * inner.a;
                        body = Color.Lerp(body, new Color(inner.r, inner.g, inner.b, body.a), i);
                        body.a = Mathf.Max(body.a, e * edge.a) * cover;
                        c = Over(c, body);
                    }
                    pixels[y * size + x] = c;
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Keycap()
        {
            const int w = 48, h = 48;
            var texture = New(w, h);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new(x + .5f - w * .5f, y + .5f - h * .5f);
                    float outer = RoundRect(p, new Vector2(w * .5f - 1, h * .5f - 1), 9);
                    float face = RoundRect(p - new Vector2(0, 3.5f), new Vector2(w * .5f - 4, h * .5f - 5.5f), 7);
                    Color c = new(0, 0, 0, 0);
                    float co = Mathf.Clamp01(.5f - outer);
                    if (co > 0) c = new Color(.44f, .32f, .16f, co);
                    float cf = Mathf.Clamp01(.5f - face);
                    if (cf > 0)
                    {
                        float v = y / (float)h;
                        Color top = Color.Lerp(new Color(.85f, .74f, .52f), new Color(.99f, .93f, .78f), v);
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(face + .8f) / 1.2f);
                        top = Color.Lerp(top, new Color(1f, .97f, .88f), rim * .5f);
                        top.a = cf;
                        c = Over(c, top);
                    }
                    pixels[y * w + x] = c;
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Disc(int size, float hole)
        {
            var texture = New(size, size);
            var pixels = new Color[size * size];
            float r = size * .5f - 1, inner = r * hole;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                    float a = Mathf.Clamp01(r - d + .5f) * (hole > 0 ? Mathf.Clamp01(d - inner + .5f) : 1);
                    pixels[y * size + x] = new Color(1, 1, 1, a);
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Diamond(int size)
        {
            var texture = New(size, size);
            var pixels = new Color[size * size];
            float r = size * .5f - 2;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(x + .5f - size * .5f) + Mathf.Abs(y + .5f - size * .5f);
                    float a = Mathf.Clamp01((r - d) * .7f + .5f);
                    float facet = Mathf.Clamp01(1f - Mathf.Abs(d - r * .55f) / 1.2f) * .35f;
                    pixels[y * size + x] = new Color(1 - facet, 1 - facet, 1 - facet, a);
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Glow(int size)
        {
            var texture = New(size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude / (size * .5f);
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2.4f));
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Chevron(int size)
        {
            var texture = New(size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = (x + .5f) / size - .5f, py = (y + .5f) / size - .5f;
                    float d = Mathf.Abs(Mathf.Abs(py) + px * .9f - .14f) * size;
                    float a = Mathf.Clamp01(4.5f - d) * (px > -.28f && px < .3f && Mathf.Abs(py) < .36f ? 1 : 0);
                    pixels[y * size + x] = new Color(1, 1, 1, a);
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D CaptionBand()
        {
            const int w = 256, h = 64;
            var texture = New(w, h);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hx = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / (w * .22f)));
                    float vy = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(y, h - 1 - y) / (h * .3f)));
                    pixels[y * w + x] = new Color(.01f, .015f, .02f, .8f * hx * vy);
                }
            texture.SetPixels(pixels);
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Rule(int w)
        {
            var texture = New(w, 1);
            for (int x = 0; x < w; x++)
                texture.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.Min(x, w - 1 - x) / (w * .35f))));
            texture.Apply(true);
            return texture;
        }
    }
}
