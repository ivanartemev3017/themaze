using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static MazeRunner.UIKit;

namespace MazeRunner
{
    /// <summary>All menu-type screens. Each builds itself into the given root.</summary>
    public static class Screens
    {
        static readonly Vector2 Mid = new(0.5f, 0.5f);
        static App App => App.I;

        // ── main menu ───────────────────────────────────────────────────────────
        public static void Menu(RectTransform root)
        {
            SideShade(root, 1150f);

            var title = Text(root, Loc.Get("title"), 168, Ink, title: true, TextAlignmentOptions.Left);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1100, 200), new Vector2(110, -120), new Vector2(0, 1));
            title.characterSpacing = 6;
            var tag = Text(root, Loc.Get("tagline"), 46, Amber, false, TextAlignmentOptions.Left);
            tag.rectTransform.Place(new Vector2(0, 1), new Vector2(1000, 70), new Vector2(118, -320), new Vector2(0, 1));

            int ch = Mathf.Clamp(Save.D.LastChapter, 0, LevelConfig.ChapterCount - 1);
            int lv = Save.NextLevel(ch);
            if (Save.Paywalled(ch, lv)) { ch = 0; lv = Save.NextLevel(0); }

            var play = Button(root, Loc.Get("play"), () => App.Play(LevelConfig.For(ch, lv)), Style.Primary, 64);
            play.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(620, 150), new Vector2(110, 430), new Vector2(0, 0));
            var sub = Text(play.transform, $"{Loc.Get("ch" + ch)} · {Loc.Get("level")} {lv + 1}", 30, new Color(0.16f, 0.09f, 0.02f, 0.7f));
            sub.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(600, 40), new Vector2(0, 14), new Vector2(0.5f, 0));
            var playLabel = play.GetComponentInChildren<TextMeshProUGUI>();
            playLabel.rectTransform.offsetMin = new Vector2(0, 30);
            play.transform.DOScale(1.035f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(play.gameObject);

            var escape = Button(root, Loc.Get("escape"), App.StartEscape, Style.Secondary, 46);
            escape.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(300, 150), new Vector2(750, 430), new Vector2(0, 0));
            var escLabel = escape.GetComponentInChildren<TextMeshProUGUI>();
            escLabel.rectTransform.offsetMin = new Vector2(0, 30);
            string escInfo = Save.D.EscapeBest > 0 ? Loc.F("escape_best", Save.D.EscapeBest) : Loc.Get("escape_new");
            var escSub = Text(escape.transform, escInfo, 26, Muted);
            escSub.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(290, 40), new Vector2(0, 16), new Vector2(0.5f, 0));

            var levels = Button(root, Loc.Get("levels"), () => App.ShowLevels(ch), Style.Secondary, 44);
            levels.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(300, 110), new Vector2(110, 290), new Vector2(0, 0));

            var daily = Button(root, Loc.Get("daily"), () => App.Play(LevelConfig.Daily(System.DateTime.Now)), Style.Secondary, 38);
            daily.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(300, 110), new Vector2(430, 290), new Vector2(0, 0));

            string today = System.DateTime.Now.ToString("yyyy-MM-dd");
            string dailyInfo = Save.D.DailyDate == today ? Loc.F("daily_best", Loc.Time(Save.D.DailyBest)) : Loc.F("daily_sub", Save.D.DailyStreak);
            var di = Text(root, dailyInfo, 28, Muted, false, TextAlignmentOptions.Left);
            di.rectTransform.Place(new Vector2(0, 0), new Vector2(700, 40), new Vector2(118, 236), new Vector2(0, 0));

            int total = 0; for (int c = 0; c < LevelConfig.ChapterCount; c++) total += Save.ChapterStars(c);
            var stars = Image(root, "StarIcon", Star, Gold);
            stars.rectTransform.Place(new Vector2(0, 0), new Vector2(44, 44), new Vector2(118, 120), new Vector2(0, 0));
            var st = Text(root, $"{total} / {LevelConfig.ChapterCount * LevelConfig.LevelsPerChapter * 3}", 34, Ink, false, TextAlignmentOptions.Left);
            st.rectTransform.Place(new Vector2(0, 0), new Vector2(230, 44), new Vector2(176, 120), new Vector2(0, 0));

            var skins = Button(root, Loc.Get("skins"), App.ShowSkins, Style.Ghost, 36);
            skins.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(300, 96), new Vector2(430, 94), new Vector2(0, 0));
            var dot = MazeRunner.Skins.Current.LightOr(AssetBank.I.Theme(ch).Torch);
            var sw = Image(skins.transform, "Swatch", CircleSprite, dot);
            sw.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(30, 30), new Vector2(26, 0), new Vector2(0, 0.5f));

            if (!Save.FullUnlocked)
            {
                var full = Button(root, Loc.Get("menu_full"), App.ShowUnlock, Style.Secondary, 36);
                full.GetComponent<RectTransform>().Place(new Vector2(1, 0), new Vector2(430, 104), new Vector2(-50, 50), new Vector2(1, 0));
                full.GetComponent<Image>().color = new Color(0.10f, 0.07f, 0.03f, 0.88f);
                full.GetComponentInChildren<TextMeshProUGUI>().color = Amber;
            }

            var gear = IconButton(root, Gear, App.ShowSettings, 110);
            gear.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(110, 110), new Vector2(-50, -50));
        }

        // ── a new world opens ───────────────────────────────────────────────────
        public static void NewWorld(RectTransform root, System.Action tryIt, System.Action later)
        {
            SideShade(root, 1350f);
            var small = Text(root, Loc.Get("world_new"), 46, Amber, true, TextAlignmentOptions.Left);
            small.rectTransform.Place(new Vector2(0, 1), new Vector2(1100, 70), new Vector2(116, -130), new Vector2(0, 1));
            var name = Text(root, Loc.Get("ch1"), 140, Ink, title: true, TextAlignmentOptions.Left);
            name.rectTransform.Place(new Vector2(0, 1), new Vector2(1250, 170), new Vector2(110, -200), new Vector2(0, 1));
            var sub = Text(root, Loc.F("world_sub", Save.TrialLevels), 42, Ink, false, TextAlignmentOptions.TopLeft);
            sub.rectTransform.Place(new Vector2(0, 1), new Vector2(980, 170), new Vector2(116, -400), new Vector2(0, 1));
            var go = Button(root, Loc.Get("world_try"), tryIt, Style.Primary, 50);
            go.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(820, 150), new Vector2(110, 260), new Vector2(0, 0));
            go.transform.DOScale(1.03f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(go.gameObject);
            var no = Button(root, Loc.Get("later"), later, Style.Ghost, 42);
            no.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(300, 110), new Vector2(110, 130), new Vector2(0, 0));
            string price = Store.I != null ? Store.I.Price : "";
            if (!string.IsNullOrEmpty(price))
            {
                var p = Text(root, Loc.F("world_price", price), 30, Muted, false, TextAlignmentOptions.Left);
                p.rectTransform.Place(new Vector2(0, 0), new Vector2(1000, 44), new Vector2(118, 66), new Vector2(0, 0));
            }
        }

        static void SideShade(RectTransform root, float width)
        {
            var shade = Image(root, "Shade", Gradient, new Color(0, 0, 0, 0.88f));
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(0, 1);
            shade.rectTransform.pivot = new Vector2(0, 0.5f);
            shade.rectTransform.sizeDelta = new Vector2(width, 0);
        }

        static Sprite _gradient;
        static Sprite Gradient
        {
            get
            {
                if (_gradient != null) return _gradient;
                var tex = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 256; i++) { float t = i / 255f; tex.SetPixel(i, 0, new Color(1, 1, 1, Mathf.Pow(1f - t, 1.4f))); }
                tex.Apply();
                return _gradient = Sprite.Create(tex, new Rect(0, 0, 256, 1), new Vector2(0.5f, 0.5f));
            }
        }

        // ── skins ───────────────────────────────────────────────────────────────
        public static void Skins(RectTransform root)
        {
            var bg = Image(root, "Bg", null, new Color(0.02f, 0.02f, 0.03f, 0.72f));
            bg.rectTransform.Fill();

            var back = IconButton(root, Arrow, App.ShowMenu, 110);
            back.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(110, 110), new Vector2(50, -50));
            back.transform.GetChild(0).localRotation = Quaternion.Euler(0, 0, 90);

            var title = Text(root, Loc.Get("skins_title"), 84, Ink, title: true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1200, 110), new Vector2(0, -50), new Vector2(0.5f, 1));
            var sub = Text(root, Loc.F("skins_sub", Save.TotalStars(), Save.D.EscapeBest), 32, Muted);
            sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1400, 50), new Vector2(0, -160), new Vector2(0.5f, 1));

            var all = MazeRunner.Skins.All;
            var current = MazeRunner.Skins.Current;
            var torch = AssetBank.I.Theme(Mathf.Clamp(Save.D.LastChapter, 0, LevelConfig.ChapterCount - 1)).Torch;
            var grid = Node(root, "Grid").Place(Mid, new Vector2(1500, 690), new Vector2(0, -90));
            const int cols = 3;
            for (int i = 0; i < all.Length; i++)
            {
                int idx = i;
                var sk = all[i];
                bool open = sk.Unlocked, sel = sk == current;
                int col = i % cols, row = i / cols;
                var card = Panel(grid, "Skin" + i, sel ? new Color(1f, 0.69f, 0.26f, 0.24f) : open ? PanelSoft : new Color(1, 1, 1, 0.03f));
                card.rectTransform.Place(new Vector2(0, 1), new Vector2(480, 210), new Vector2(col * 510f, -row * 240f), new Vector2(0, 1));

                var light = sk.LightOr(torch);
                var halo = Image(card.transform, "Halo", Soft, new Color(light.r, light.g, light.b, open ? 0.55f : 0.12f));
                halo.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(190, 190), new Vector2(10, 0), new Vector2(0, 0.5f));
                var orb = Image(card.transform, "Orb", CircleSprite, open ? Color.Lerp(light, Color.white, 0.25f) : new Color(1, 1, 1, 0.12f));
                orb.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(76, 76), new Vector2(67, 0), new Vector2(0, 0.5f));
                if (sk.Trail && open)
                {
                    var ring = Image(card.transform, "Ring", RingSprite, light);
                    ring.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(112, 112), new Vector2(49, 0), new Vector2(0, 0.5f));
                }
                if (!open)
                {
                    var l = Image(card.transform, "Lock", Lock, new Color(1, 1, 1, 0.5f));
                    l.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(54, 54), new Vector2(78, 0), new Vector2(0, 0.5f));
                }

                var name = Text(card.transform, sk.Name, 40, open ? Ink : Muted, title: true, TextAlignmentOptions.Left);
                name.rectTransform.Place(new Vector2(0, 1), new Vector2(270, 60), new Vector2(200, -40), new Vector2(0, 1));
                string status = sel ? Loc.Get("skin_on") : open ? Loc.Get("skin_pick")
                    : sk.Escape > 0 ? Loc.F("skin_need_escape", sk.Escape) : Loc.F("skin_need_stars", sk.Stars);
                var st = Text(card.transform, status, 30, sel ? Amber : open ? Teal : Muted, false, TextAlignmentOptions.Left);
                st.rectTransform.Place(new Vector2(0, 0), new Vector2(270, 80), new Vector2(200, 30), new Vector2(0, 0));

                if (open && !sel)
                {
                    var btn = card.gameObject.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => { Sfx.I?.Click(); MazeRunner.Skins.Select(idx); App.ShowSkins(); });
                    card.gameObject.AddComponent<PressFx>();
                }
            }
        }

        // ── level select ────────────────────────────────────────────────────────
        public static void Levels(RectTransform root, int chapter)
        {
            var bg = Image(root, "Bg", null, new Color(0.02f, 0.02f, 0.03f, 0.72f));
            bg.rectTransform.Fill();

            var back = IconButton(root, Arrow, App.ShowMenu, 110);
            back.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(110, 110), new Vector2(50, -50));
            back.transform.GetChild(0).localRotation = Quaternion.Euler(0, 0, 90);

            // Chapter tabs.
            for (int c = 0; c < LevelConfig.ChapterCount; c++)
            {
                int cc = c;
                bool sel = c == chapter;
                var tab = Button(root, "", () => App.ShowLevels(cc), sel ? Style.Primary : Style.Secondary);
                tab.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(385, 120), new Vector2((c - (LevelConfig.ChapterCount - 1) * 0.5f) * 402, -50), new Vector2(0.5f, 1));
                var name = Text(tab.transform, Loc.Get("ch" + c), 28, sel ? AmberDark : Ink, title: true);
                name.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(375, 60), new Vector2(0, -12), new Vector2(0.5f, 1));
                bool open = Save.ChapterOwned(c);
                var infoColor = sel ? new Color(0.16f, 0.09f, 0.02f, 0.75f) : Muted;
                var info = Text(tab.transform, open ? $"{Save.ChapterStars(c)}/{LevelConfig.LevelsPerChapter * 3}" : Loc.F("trial", Save.TrialLevels), 28, infoColor);
                info.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(375, 40), new Vector2(open ? 18 : 0, 12), new Vector2(0.5f, 0));
                if (open)
                {
                    var si = Image(tab.transform, "StarIcon", Star, infoColor);
                    si.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(30, 30), new Vector2(-62, 17), new Vector2(0.5f, 0));
                }
            }

            var grid = Node(root, "Grid").Place(Mid, new Vector2(1640, 720), new Vector2(0, -70));
            bool owned = Save.ChapterOwned(chapter);
            int next = Save.NextLevel(chapter);
            const int cols = 10;
            for (int i = 0; i < LevelConfig.LevelsPerChapter; i++)
            {
                int lv = i;
                int col = i % cols, row = i / cols;
                bool open = Save.LevelOpen(chapter, i);
                int stars = Save.StarsOf(chapter, i);
                var tile = Panel(grid, "L" + i, open ? (i == next ? new Color(1f, 0.69f, 0.26f, 0.22f) : PanelSoft) : new Color(1, 1, 1, 0.03f));
                tile.rectTransform.Place(new Vector2(0, 1), new Vector2(148, 200), new Vector2(col * 165f + 8, -row * 240f), new Vector2(0, 1));
                if (open)
                {
                    var btn = tile.gameObject.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => { Sfx.I?.Click(); App.Play(LevelConfig.For(chapter, lv)); });
                    tile.gameObject.AddComponent<PressFx>();
                    var num = Text(tile.transform, (i + 1).ToString(), 64, i == next ? Amber : Ink, title: true);
                    num.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(140, 100), new Vector2(0, -30), new Vector2(0.5f, 1));
                    for (int s = 0; s < 3; s++)
                    {
                        var si = Image(tile.transform, "s", Star, s < stars ? Gold : StarEmpty);
                        si.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(38, 38), new Vector2((s - 1) * 40, 26), new Vector2(0.5f, 0));
                    }
                    if (i == next) tile.transform.DOScale(1.05f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(tile.gameObject);
                }
                else
                {
                    bool paid = Save.Paywalled(chapter, i);
                    var l = Image(tile.transform, "Lock", Lock, paid ? new Color(1f, 0.69f, 0.26f, 0.45f) : new Color(1, 1, 1, 0.18f));
                    l.rectTransform.Place(Mid, new Vector2(64, 64));
                    if (paid)
                    {
                        var btn = tile.gameObject.AddComponent<Button>();
                        btn.transition = Selectable.Transition.None;
                        btn.onClick.AddListener(() => { Sfx.I?.Click(); App.ShowUnlock(); });
                    }
                }
            }

            if (!owned)
            {
                var b = Button(root, UnlockLabel(), App.ShowUnlock, Style.Primary, 40);
                b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(620, 100), new Vector2(0, 26), new Vector2(0.5f, 0));
            }
        }

        static string UnlockLabel()
        {
            var price = Store.I != null ? Store.I.Price : "";
            return string.IsNullOrEmpty(price) ? Loc.Get("unlock") : $"{Loc.Get("unlock")} · {price}";
        }

        // ── overlays ────────────────────────────────────────────────────────────
        static RectTransform Card(RectTransform overlay, Vector2 size)
        {
            var card = Panel(overlay, "Card", PanelColor);
            card.rectTransform.Place(Mid, size);
            card.transform.localScale = Vector3.one * 0.9f;
            card.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(card.gameObject);
            return card.rectTransform;
        }

        static TextMeshProUGUI Heading(RectTransform card, string text, Color color, float y = -50)
        {
            var t = Text(card, text, 84, color, title: true);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(card.sizeDelta.x - 60, 110), new Vector2(0, y), new Vector2(0.5f, 1));
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMin = 40; t.fontSizeMax = 84;
            return t;
        }

        static void Stack(RectTransform card, float startY, params (string label, System.Action action, Style style)[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                var (label, action, style) = buttons[i];
                var b = Button(card, label, action, style, 46);
                b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), new Vector2(520, 116), new Vector2(0, startY - i * 136), new Vector2(0.5f, 1));
            }
        }

        public static void Pause(RectTransform overlay)
        {
            var card = Card(overlay, new Vector2(680, 720));
            Heading(card, Loc.Get("paused"), Ink);
            Stack(card, -200,
                (Loc.Get("resume"), App.CloseOverlay, Style.Primary),
                (Loc.Get("retry"), App.Retry, Style.Secondary),
                (Loc.Get("settings"), App.ShowSettings, Style.Secondary),
                (Loc.Get("menu"), App.ShowMenu, Style.Ghost));
        }

        public static void Settings(RectTransform overlay)
        {
            var card = Card(overlay, new Vector2(860, 900));
            Heading(card, Loc.Get("settings"), Ink);
            Toggle(card, -560, Loc.Get("cinema"), () => Save.D.Cinema, v => Save.D.Cinema = v);
            Toggle(card, -200, Loc.Get("sound"), () => Save.D.Sound, v => Save.D.Sound = v);
            Toggle(card, -320, Loc.Get("music"), () => Save.D.Music, v => Save.D.Music = v);
            Toggle(card, -440, Loc.Get("vibration"), () => Save.D.Vibration, v => Save.D.Vibration = v);
            var restore = Button(card, Loc.Get("restore"), () => Store.I?.Restore(), Style.Ghost, 34);
            restore.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(400, 90), new Vector2(0, 150), new Vector2(0.5f, 0));
            var close = Button(card, Loc.Get("back"), App.CloseOverlay, Style.Secondary, 42);
            close.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(400, 110), new Vector2(0, 40), new Vector2(0.5f, 0));
        }

        static void Toggle(RectTransform card, float y, string label, System.Func<bool> get, System.Action<bool> set)
        {
            var row = Node(card, label).Place(new Vector2(0.5f, 1), new Vector2(700, 100), new Vector2(0, y), new Vector2(0.5f, 1));
            var t = Text(row, label, 44, Ink, false, TextAlignmentOptions.Left);
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(470, 80), Vector2.zero, new Vector2(0, 0.5f));
            Button btn = null;
            btn = Button(row, get() ? Loc.Get("on") : Loc.Get("off"), () =>
            {
                set(!get());
                Save.Flush();
                Sfx.I?.Apply();
                btn.GetComponentInChildren<TextMeshProUGUI>().text = get() ? Loc.Get("on") : Loc.Get("off");
                btn.GetComponent<Image>().color = get() ? Amber : new Color(1, 1, 1, 0.1f);
                btn.GetComponentInChildren<TextMeshProUGUI>().color = get() ? AmberDark : Ink;
            }, get() ? Style.Primary : Style.Secondary, 38);
            btn.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(200, 90), Vector2.zero, new Vector2(1, 0.5f));
        }

        public static void Unlock(RectTransform overlay)
        {
            var card = Card(overlay, new Vector2(1000, 820));
            Heading(card, Loc.Get("unlock_title"), Amber);
            for (int c = 1; c < LevelConfig.ChapterCount; c++)
            {
                var chip = Panel(card, "Chip", PanelSoft, false);
                chip.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(295, 90), new Vector2((c - 2f) * 308, -190), new Vector2(0.5f, 1));
                var ct = Text(chip.transform, Loc.Get("ch" + c), 28, Ink, title: true);
                ct.rectTransform.Fill();
            }
            var body = Text(card, Loc.Get("unlock_body"), 38, Ink);
            body.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(860, 140), new Vector2(0, -300), new Vector2(0.5f, 1));
            var buy = Button(card, UnlockLabel(), () => Store.I?.Buy(), Style.Primary, 50);
            buy.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(640, 130), new Vector2(0, 160), new Vector2(0.5f, 0));
            var close = Button(card, Loc.Get("back"), App.CloseOverlay, Style.Ghost, 38);
            close.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(400, 100), new Vector2(0, 40), new Vector2(0.5f, 0));
        }

        public static void Result(RectTransform overlay, LevelResult r)
        {
            var card = Card(overlay, new Vector2(900, 900));
            if (r.Cfg.IsEscape)
            {
                Heading(card, Loc.Get("escape_over"), Danger, -50);
                card.Place(new Vector2(1f, 0.5f), new Vector2(800, 900), new Vector2(-60, 0), new Vector2(1f, 0.5f));
                string reason = r.Near ? $"{Loc.Get(r.LeftKey ? "left_key" : "left_exit")} <color=#4FE0C0>{Loc.F("metres", r.Left)}</color>" : Loc.Get(r.Reason == "caught" ? "caught_sub" : "timeout_sub");
                var why = Text(card, reason, 34, Muted);
                why.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(800, 60), new Vector2(0, -165), new Vector2(0.5f, 1));
                var big = Text(card, r.EscapeMazes.ToString(), 220, r.NewBest ? Amber : Ink, title: true);
                big.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(600, 240), new Vector2(0, -230), new Vector2(0.5f, 1));
                big.transform.localScale = Vector3.zero;
                big.transform.DOScale(1f, 0.5f).SetEase(Ease.OutBack).SetDelay(0.25f).SetUpdate(true).SetLink(big.gameObject);
                var lbl = Text(card, Loc.Get("escape_mazes"), 38, Ink);
                lbl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(800, 60), new Vector2(0, -470), new Vector2(0.5f, 1));
                string best = r.NewBest ? $"<color=#FFB042>{Loc.Get("new_best")}</color>" : Loc.F("escape_best", Save.D.EscapeBest);
                var bl = Text(card, best, 40, Muted, title: true);
                bl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(800, 60), new Vector2(0, -540), new Vector2(0.5f, 1));
                var again = Button(card, Loc.Get("escape_again"), App.Retry, Style.Primary, 46);
                again.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(420, 130), new Vector2(170, 50), new Vector2(0.5f, 0));
                var menuB = Button(card, Loc.Get("menu"), App.ShowMenu, Style.Secondary, 44);
                menuB.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(300, 130), new Vector2(-220, 50), new Vector2(0.5f, 0));
                return;
            }
            if (r.Won)
            {
                Heading(card, Loc.Get(r.Cfg.Boss ? "boss_won" : "escaped"), r.Cfg.Boss ? Gold : Teal, -40);
                // Stars pop in one by one.
                bool[] got = { r.StarExit, r.StarPar, r.StarShards };
                for (int i = 0; i < 3; i++)
                {
                    var bgStar = Image(card, "StarBg", Star, StarEmpty);
                    var pos = new Vector2((i - 1) * 170, i == 1 ? -190 : -215);
                    bgStar.rectTransform.Place(new Vector2(0.5f, 1), Vector2.one * 150, pos, new Vector2(0.5f, 1));
                    if (!got[i]) continue;
                    var s = Image(card, "Star", Star, Gold);
                    s.rectTransform.Place(new Vector2(0.5f, 1), Vector2.one * 150, pos, new Vector2(0.5f, 1));
                    s.transform.localScale = Vector3.zero;
                    int idx = i;
                    s.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.35f + i * 0.28f).SetUpdate(true).SetLink(s.gameObject)
                        .OnStart(() => Sfx.I?.Shard());
                }

                string[] lines =
                {
                    Loc.Get("star_exit"),
                    Loc.F("star_par", Loc.Time(r.Cfg.ParTime)),
                    Loc.Get("star_shards"),
                };
                for (int i = 0; i < 3; i++)
                {
                    var icon = Image(card, "Bullet", Star, got[i] ? Gold : StarEmpty);
                    icon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(34, 34), new Vector2(-290, -408 - i * 52), new Vector2(0.5f, 1));
                    var t = Text(card, lines[i], 34, got[i] ? Ink : Muted, false, TextAlignmentOptions.Left);
                    t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(540, 50), new Vector2(20, -400 - i * 52), new Vector2(0.5f, 1));
                }

                string timeLine = $"{Loc.Get("time")}  {Loc.Time(r.Time)}";
                if (r.NewBest) timeLine += $"   <color=#FFB042>{Loc.Get("new_best")}</color>";
                var tl = Text(card, timeLine, 40, Ink, title: true);
                tl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(800, 60), new Vector2(0, -570), new Vector2(0.5f, 1));

                var next = Button(card, Loc.Get(r.Cfg.IsDaily ? "menu" : "next"), App.PlayNext, Style.Primary, 52);
                next.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(380, 130), new Vector2(215, 50), new Vector2(0.5f, 0));
                var retry = Button(card, Loc.Get("retry"), App.Retry, Style.Secondary, 44);
                retry.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(300, 130), new Vector2(-140, 50), new Vector2(0.5f, 0));
                var menu = IconButton(card, Arrow, App.ShowMenu, 100);
                menu.GetComponent<RectTransform>().Place(new Vector2(0, 0), new Vector2(100, 100), new Vector2(40, 65), new Vector2(0, 0));
                menu.transform.GetChild(0).localRotation = Quaternion.Euler(0, 0, 90);
            }
            else
            {
                // The map of the run stays visible on the left (Cinema.Aftermath); the card keeps to the right.
                bool caught = r.Reason == "caught";
                card.Place(new Vector2(1f, 0.5f), new Vector2(760, 860), new Vector2(-70, 0), new Vector2(1f, 0.5f));
                Heading(card, Loc.Get(caught ? "caught" : "timeout"), Danger, -50);
                if (r.Near)
                {
                    var lead = Text(card, Loc.Get(r.LeftKey ? "left_key" : "left_exit"), 36, Ink);
                    lead.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(700, 60), new Vector2(0, -180), new Vector2(0.5f, 1));
                    var big = Text(card, Loc.F("metres", r.Left), 170, r.LeftKey ? Gold : Teal, title: true);
                    big.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(700, 190), new Vector2(0, -240), new Vector2(0.5f, 1));
                    big.transform.localScale = Vector3.zero;
                    big.transform.DOScale(1f, 0.5f).SetEase(Ease.OutBack).SetDelay(1.1f).SetUpdate(true).SetLink(big.gameObject).OnStart(() => Sfx.I?.Boom(0.5f));
                    if (r.Closer)
                    {
                        var cl = Text(card, Loc.Get("closer"), 34, Amber);
                        cl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(700, 50), new Vector2(0, -440), new Vector2(0.5f, 1));
                    }
                }
                else
                {
                    var sub = Text(card, Loc.Get(caught ? r.Cfg.Boss ? "boss_caught" : "caught_sub" : "timeout_sub"), 40, Muted);
                    sub.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(660, 140), new Vector2(0, -240), new Vector2(0.5f, 1));
                }
                Stack(card, -530,
                    (Loc.Get("retry"), App.Retry, Style.Primary),
                    (Loc.Get("menu"), App.ShowMenu, Style.Secondary));
            }
        }

        // ── toast outside gameplay ──────────────────────────────────────────────
        public static void FloatingToast(RectTransform canvas, string text, bool top = false)
        {
            var p = Panel(canvas, "Toast", new Color(0, 0, 0, 0.8f), false);
            if (top) p.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1100, 80), new Vector2(0, -8), new Vector2(0.5f, 1));
            else p.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(1100, 110), new Vector2(0, 80), new Vector2(0.5f, 0));
            var t = Text(p.transform, text, 36, Ink);
            t.rectTransform.Fill(16);
            p.raycastTarget = t.raycastTarget = false;
            p.gameObject.AddComponent<ToastLife>();
        }
    }

    /// <summary>Fades a toast in and out on its own clock: changing screens kills all tweens and must not leave it hanging.</summary>
    sealed class ToastLife : MonoBehaviour
    {
        CanvasGroup _group; float _age;

        void Awake() { _group = gameObject.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false; }

        void Update()
        {
            _age += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            transform.SetAsLastSibling();
            _group.alpha = Mathf.Min(_age / 0.2f, (3f - _age) / 0.4f);
            if (_age >= 3f) Destroy(gameObject);
        }
    }
}
