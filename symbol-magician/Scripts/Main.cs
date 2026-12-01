using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SymbolMagician;

public partial class Main : Control
{
    GameEngine? _engine;
    BoardArt? _board;
    ColorRect? _buildDim;
    Control? _handLayer;
    Control? _overlay;
    PanelContainer? _targetPanel;
    PanelContainer? _settingsPanel;
    PanelContainer? _gameOverPanel;
    bool _overlayResizeQueued;
    HBoxContainer? _topBar;
    Label? _logoLabel;
    Button? _backButton;
    HBoxContainer? _actionBar;
    PanelContainer? _healthPanel;
    PanelContainer? _playerHudPanel;
    Control? _modeCard;
    Control? _modePageContent;
    Control? _modeBackdrop;
    Control? _modeArt;
    Label? _modeTitle;
    Control? _modeDetail;
    Control? _modeRow;
    Control? _menuLayout;
    Control? _menuHero;
    PanelContainer? _menuPanel;
    Button? _construct;
    Button? _pass;
    Label? _round;
    Label? _turn;
    Label? _hint;
    Label? _playerHud;
    Label? _playerHpText;
    ProgressBar? _playerHpBar;
    Tween? _hpTween;
    Tween? _handDealTween;
    readonly List<Tween> _feedbackTweens = new();
    readonly Dictionary<Control, Tween> _modeHoverTweens = new();
    readonly Dictionary<Control, (Label Summary, Label Description)> _modeLabels = new();
    readonly Dictionary<Control, Control> _modeVisuals = new();
    Tween? _modeRevealTween;
    Tween? _modeDetailTween;
    Control? _activeModeCard;
    double _hpTweenTarget = -1;
    bool _aiBusy;
    bool _building;
    bool _simple;
    bool _useUltimate;
    bool _extraTarget;
    bool _forcedPassThisTurn;
    bool _fastAi;
    bool _targeting;
    bool _modesReady;
    bool _compactModes;
    int _modeHoverSerial;
    bool? _modeDetailSimple;
    bool _handDealing;
    PlayOption? _pending;
    PlayerState? _firstTarget;
    readonly HashSet<int> _selected = new();
    readonly List<Button> _cards = new();
    Label? _aiHandLabel;
    string _lastHandSignature = "";
    int _lastHandOwner = -1;
    bool _lastHandWasHuman;
    int _hoveredCard = -1;
    bool _attackBusy;

    static readonly Color Gold = new(1f, .82f, .34f);
    static readonly Color Violet = new(.48f, .22f, .84f);

    public override void _Ready() => BuildMenu();

    public override void _Notification(int what)
    {
        if (what != NotificationResized) return;
        if (_engine != null)
        {
            ApplyResponsiveLayout();
            if (_targeting && _pending != null)
                QueueOverlayRefresh(nameof(RefreshTargetOverlay));
            else if (_gameOverPanel != null && _engine.GameOver)
                QueueOverlayRefresh(nameof(RefreshGameOverOverlay));
        }
        else if (_modeRow != null && _modesReady)
            ApplyModeLayout();
        else if (_menuLayout != null)
            ApplyMenuLayout();
        if (_settingsPanel != null)
            QueueOverlayRefresh(nameof(RefreshSettingsOverlay));
    }

    void QueueOverlayRefresh(string method)
    {
        if (_overlayResizeQueued) return;
        _overlayResizeQueued = true;
        CallDeferred(method);
    }

    void RefreshTargetOverlay()
    {
        _overlayResizeQueued = false;
        if (_targeting && _pending != null)
            ShowTarget(_pending);
    }

    void RefreshSettingsOverlay()
    {
        _overlayResizeQueued = false;
        if (_settingsPanel != null)
            ShowSettings();
    }

    void RefreshGameOverOverlay()
    {
        _overlayResizeQueued = false;
        if (_gameOverPanel != null && _engine?.GameOver == true)
            ShowGameOver();
    }

    static void Full(Control c)
    {
        c.SetAnchorsPreset(LayoutPreset.FullRect);
        c.OffsetLeft = 0; c.OffsetTop = 0; c.OffsetRight = 0; c.OffsetBottom = 0;
    }

    static StyleBoxFlat Style(Color c, int radius = 8, int border = 0, Color? borderColor = null)
    {
        var s = new StyleBoxFlat { BgColor = c };
        s.CornerRadiusTopLeft = radius; s.CornerRadiusTopRight = radius;
        s.CornerRadiusBottomLeft = radius; s.CornerRadiusBottomRight = radius;
        if (border > 0)
        {
            s.BorderWidthLeft = border; s.BorderWidthRight = border;
            s.BorderWidthTop = border; s.BorderWidthBottom = border;
            s.BorderColor = borderColor ?? Colors.White;
        }
        s.ShadowColor = new Color(0, 0, 0, .32f);
        s.ShadowSize = radius > 0 ? 6 : 0;
        s.ShadowOffset = new Vector2(0, 3);
        return s;
    }

    static Label Text(string value, int size, Color color = default)
    {
        var l = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color == default ? Colors.White : color);
        l.AddThemeConstantOverride("outline_size", size >= 20 ? 2 : 1);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .42f));
        return l;
    }

    static Button Button(string value, Color color, int width, int height = 44)
    {
        var b = new Button { Text = value, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand };
        b.CustomMinimumSize = new Vector2(width, height);
        b.Size = new Vector2(width, height);
        b.AddThemeFontSizeOverride("font_size", 16);
        b.AddThemeStyleboxOverride("normal", Style(color, 8));
        b.AddThemeStyleboxOverride("hover", Style(color.Lightened(.14f), 8, 1, new Color(1, 1, 1, .35f)));
        b.AddThemeStyleboxOverride("pressed", Style(color.Darkened(.12f), 8, 1, Gold));
        b.MouseEntered += () =>
        {
            if (b.Disabled) return;
            b.PivotOffset = new Vector2(width * .5f, height * .5f);
            b.CreateTween().TweenProperty(b, "scale", new Vector2(1.035f, 1.035f), .11f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        };
        b.MouseExited += () =>
        {
            b.CreateTween().TweenProperty(b, "scale", Vector2.One, .13f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        };
        return b;
    }

    static PanelContainer Panel(Color color, Color? edge = null)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Style(color, 8, edge.HasValue ? 1 : 0, edge));
        return p;
    }

    void Clear()
    {
        _modeRevealTween?.Kill(); _modeRevealTween = null;
        _modeDetailTween?.Kill(); _modeDetailTween = null;
        _activeModeCard = null;
        _modeDetailSimple = null;
        foreach (var tween in _modeHoverTweens.Values.ToList()) tween.Kill();
        _modeHoverTweens.Clear();
        _modeLabels.Clear();
        _modeVisuals.Clear();
        _hpTween?.Kill(); _hpTween = null; _hpTweenTarget = -1;
        _handDealTween?.Kill(); _handDealTween = null; _handDealing = false;
        foreach (var tween in _feedbackTweens.ToList())
            tween.Kill();
        _feedbackTweens.Clear();
        foreach (Node n in GetChildren().Cast<Node>().ToList()) n.QueueFree();
        _overlay = null; _targetPanel = null; _settingsPanel = null; _gameOverPanel = null; _overlayResizeQueued = false; _board = null; _buildDim = null; _handLayer = null; _topBar = null; _logoLabel = null; _backButton = null; _actionBar = null; _healthPanel = null; _playerHudPanel = null; _modeCard = null; _modePageContent = null; _modeBackdrop = null; _modeArt = null; _modeTitle = null; _modeDetail = null; _modeRow = null; _menuLayout = null; _menuHero = null; _menuPanel = null; _playerHud = null; _playerHpText = null; _playerHpBar = null; _cards.Clear(); _aiHandLabel = null; _selected.Clear(); _lastHandSignature = ""; _lastHandOwner = -1; _lastHandWasHuman = false; _hoveredCard = -1; _targeting = false; _modesReady = false; _attackBusy = false;
    }

    void BuildMenu()
    {
        _engine = null; _aiBusy = false; _building = false; Clear();
        var bg = new MenuArt { MouseFilter = MouseFilterEnum.Ignore }; Full(bg); AddChild(bg);
        var layout = new Control();
        Full(layout); _menuLayout = layout; AddChild(layout);
        var hero = new VBoxContainer { CustomMinimumSize = new Vector2(520, 0), Alignment = BoxContainer.AlignmentMode.Center };
        hero.AddThemeConstantOverride("separation", 10);
        hero.AddChild(Text("象征魔术师", 56, Gold));
        hero.AddChild(Text("SYMBOL MAGICIAN", 18, new Color(.83f, .78f, .98f)));
        hero.AddChild(Text("把象征排列成方程式，让魔法在圆桌上发生。", 16, new Color(.78f, .76f, .88f)));
        _menuHero = hero; layout.AddChild(hero);
        var menu = Panel(new Color(.08f, .06f, .16f, .91f), new Color(.65f, .48f, .95f, .5f));
        menu.CustomMinimumSize = new Vector2(340, 360);
        var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        box.AddThemeConstantOverride("separation", 14);
        box.AddChild(Text("魔法桌面", 24, Gold)); box.AddChild(Text("选择一场属于你的对局", 14, new Color(.75f, .72f, .86f)));
        var enter = Button("进入游戏", Violet, 270, 56); enter.Pressed += ShowModes; box.AddChild(enter);
        var settings = Button("设置", new Color(.22f, .17f, .36f), 270); settings.Pressed += ShowSettings; box.AddChild(settings);
        var quit = Button("退出", new Color(.27f, .13f, .23f), 270); quit.Pressed += () => GetTree().Quit(); box.AddChild(quit);
        menu.AddChild(box); _menuPanel = menu; layout.AddChild(menu);
        ApplyMenuLayout();
        CallDeferred(nameof(ApplyMenuLayout));
    }

    void ApplyMenuLayout()
    {
        if (_menuLayout == null || _menuHero == null || _menuPanel == null) return;
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        float width = viewport.X;
        _menuHero.GetChild<Label>(0).AddThemeFontSizeOverride("font_size", 56);
        _menuHero.GetChild<Label>(1).Visible = true;
        _menuHero.GetChild<Label>(2).Visible = true;
        _menuPanel.CustomMinimumSize = new Vector2(340, 360);
        var menuBox = _menuPanel.GetChild<VBoxContainer>(0);
        menuBox.AddThemeConstantOverride("separation", 14);
        foreach (Node child in menuBox.GetChildren())
        {
            if (child is Button button)
            {
                float buttonHeight = button.Text == "进入游戏" ? 56f : 44f;
                button.CustomMinimumSize = new Vector2(270f, buttonHeight);
                button.Size = new Vector2(270f, buttonHeight);
            }
            else if (child is Label label)
            {
                label.AddThemeFontSizeOverride("font_size", label.Text == "魔法桌面" ? 24 : 14);
            }
        }
        // Godot's expand mode can expose a taller logical canvas than the
        // visible window. Keep the menu inside the configured 1280x860 design
        // band so it is not clipped when the host aspect ratio changes.
        float height = LayoutBandHeight(viewport);
        bool stacked = width < 900f || height < 620f;
        if (!stacked)
        {
            float heroWidth = Math.Clamp(width * .52f, 480f, 700f);
            float panelWidth = Math.Clamp(width * .27f, 300f, 360f);
            float gap = Math.Clamp(width * .06f, 36f, 88f);
            float groupWidth = heroWidth + gap + panelWidth;
            float groupX = Math.Max(18f, (width - groupWidth) * .5f);
            float heroHeight = Math.Clamp(height * .72f, 420f, 650f);
            float panelHeight = Math.Clamp(height * .52f, 300f, 380f);
            _menuHero.Position = new Vector2(groupX, Math.Max(20f, (height - heroHeight) * .5f));
            _menuHero.Size = new Vector2(heroWidth, heroHeight);
            _menuPanel.Position = new Vector2(groupX + heroWidth + gap, Math.Max(20f, (height - panelHeight) * .5f));
            _menuPanel.Size = new Vector2(panelWidth, panelHeight);
        }
        else
        {
            bool compact = width < 520f || height < 520f;
            float margin = compact ? 12f : Math.Clamp(width * .06f, 18f, 42f);
            float heroHeight = compact ? 64f : Math.Clamp(height * .46f, 220f, 360f);
            float panelWidth = Math.Clamp(width - margin * 2f, 180f, compact ? 420f : 360f);
            float panelHeight = compact ? Math.Max(196f, height - heroHeight - 30f) : Math.Clamp(height * .42f, 250f, 340f);
            _menuHero.Position = new Vector2(margin, compact ? 4f : 12f);
            _menuHero.Size = new Vector2(Math.Max(180f, width - margin * 2f), heroHeight);
            _menuPanel.Position = new Vector2((width - panelWidth) * .5f,
                compact ? Math.Max(heroHeight + 10f, height - panelHeight - 10f)
                    : Math.Min(height - panelHeight - 14f, heroHeight + 22f));
            _menuPanel.Size = new Vector2(panelWidth, panelHeight);
            _menuPanel.CustomMinimumSize = new Vector2(panelWidth, panelHeight);
            if (compact)
            {
                _menuHero.GetChild<Label>(1).Visible = false;
                _menuHero.GetChild<Label>(2).Visible = false;
                _menuHero.GetChild<Label>(0).AddThemeFontSizeOverride("font_size", 30);
                menuBox.AddThemeConstantOverride("separation", 5);
                foreach (Node child in menuBox.GetChildren())
                {
                    if (child is Button button)
                    {
                        float buttonWidth = Math.Max(150f, panelWidth - 28f);
                        float buttonHeight = button.Text == "进入游戏" ? 40f : 34f;
                        button.CustomMinimumSize = new Vector2(buttonWidth, buttonHeight);
                        button.Size = new Vector2(buttonWidth, buttonHeight);
                    }
                    else if (child is Label label)
                    {
                        label.AddThemeFontSizeOverride("font_size", label.Text == "魔法桌面" ? 19 : 12);
                    }
                }
            }
        }
    }

    void ShowModes()
    {
        _modesReady = false;
        var o = new Control(); Full(o); _overlay = o; AddChild(o);
        var modeBg = new ColorRect { Name = "ModeBackdrop", Color = new Color(.035f, .025f, .09f, .98f), MouseFilter = MouseFilterEnum.Ignore };
        Full(modeBg); _modeBackdrop = modeBg; o.AddChild(modeBg);
        var modeArt = new ModeArt { MouseFilter = MouseFilterEnum.Ignore };
        Full(modeArt); _modeArt = modeArt; o.AddChild(modeArt);
        // A full-screen white flash gives the mode page a clear scene change.
        // The page is revealed underneath it rather than popping in at its
        // final coordinates.
        var wash = new ColorRect { Color = Colors.White, Modulate = Colors.White, ZIndex = 50, MouseFilter = MouseFilterEnum.Ignore }; Full(wash); o.AddChild(wash);
        var page = new Control { Name = "ModePage", MouseFilter = MouseFilterEnum.Pass }; Full(page); _modePageContent = page; o.AddChild(page);
        var card = Panel(new Color(.22f, .12f, .35f), Gold); card.Name = "EmblemCard"; card.ZIndex = 60; card.MouseFilter = MouseFilterEnum.Ignore; card.CustomMinimumSize = new Vector2(200, 280); card.Size = new Vector2(200, 280); card.Position = new Vector2(540, 250); _modeCard = card;
        card.Modulate = new Color(1, 1, 1, 0);
        var cb = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; cb.AddChild(Text("象征", 30, Gold)); cb.AddChild(Text("◆", 72, new Color(.72f, .46f, 1f))); cb.AddChild(Text("选择魔法道路", 14)); card.AddChild(cb); page.AddChild(card);
        var title = Text("选择模式", 34, Gold); title.Name = "ModeTitle"; title.Position = new Vector2(50, 86); title.Size = new Vector2(1152, 52); title.Modulate = new Color(1, 1, 1, 0); _modeTitle = title; page.AddChild(title);
        var back = Button("返回主菜单", new Color(.15f, .1f, .28f), 150, 42);
        back.Position = new Vector2(22, 20); back.Pressed += BuildMenu; page.AddChild(back);
        // Mode cards are positioned explicitly. A GridContainer would rewrite
        // the card positions during hover tweens and make the reveal land in
        // different places depending on the current viewport.
        var row = new Control { Name = "ModeRow", Position = new Vector2(440, 220), Size = new Vector2(720, 360), MouseFilter = MouseFilterEnum.Pass }; _modeRow = row; page.AddChild(row);
        AddMode(row, true); AddMode(row, false);
        var detail = new Panel();
        detail.AddThemeStyleboxOverride("panel", Style(new Color(.08f, .055f, .18f, .96f), 8, 1, new Color(.72f, .56f, 1f, .72f)));
        detail.Name = "ModeDetail";
        detail.Modulate = new Color(1, 1, 1, 0);
        detail.Position = new Vector2(980, 250); detail.Size = new Vector2(270, 300);
        _modeDetail = detail;
        var detailBox = new VBoxContainer { Name = "ModeDetailBox", Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        detailBox.CustomMinimumSize = Vector2.Zero;
        detailBox.AddThemeConstantOverride("separation", 8);
        var detailTitle = Text("将鼠标移到模式上", 22, Gold); detailTitle.Name = "ModeDetailTitle"; detailTitle.MouseFilter = MouseFilterEnum.Ignore;
        var detailSub = Text("模式说明", 13, new Color(.78f, .74f, .9f)); detailSub.Name = "ModeDetailSub"; detailSub.MouseFilter = MouseFilterEnum.Ignore;
        var detailBody = Text("这里会显示人数、牌池、流派和对局重点。", 14, Colors.White); detailBody.Name = "ModeDetailBody"; detailBody.MouseFilter = MouseFilterEnum.Ignore;
        detailBody.AutowrapMode = TextServer.AutowrapMode.Arbitrary; detailBody.SizeFlagsVertical = SizeFlags.ExpandFill; detailBody.SizeFlagsHorizontal = SizeFlags.ExpandFill; detailBody.CustomMinimumSize = Vector2.Zero; detailBody.ClipText = true;
        detailBox.AddChild(detailTitle); detailBox.AddChild(detailSub); detailBox.AddChild(detailBody); detail.AddChild(detailBox); page.AddChild(detail);
        detail.MouseFilter = MouseFilterEnum.Stop;
        detail.MouseExited += OnModeDetailExited;
        ApplyModeLayout();
        var cardTarget = card.Position;
        var titleTarget = title.Position;
        var rowTarget = row.Position;
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        // The emblem always starts in the visual center. It only moves to the
        // left after it has appeared, which makes the intended choreography
        // readable even on a fast display.
        card.Position = new Vector2(viewport.X * .5f - card.Size.X * .5f, viewport.Y * .5f - card.Size.Y * .5f);
        title.Position = titleTarget + new Vector2(0, 22f);
        row.Position = rowTarget;
        foreach (Node node in row.GetChildren())
        {
            if (node is not Control mode) continue;
            mode.Position = new Vector2(mode.Position.X + Math.Min(52f, viewport.X * .045f), mode.Position.Y + 24f);
            mode.Scale = new Vector2(.96f, .96f);
            mode.Modulate = new Color(1, 1, 1, 0);
        }
        card.Scale = new Vector2(.84f, .84f);
        card.Visible = true;
        detail.Visible = true;
        RevealModes(o, wash, card, title, row, cardTarget, titleTarget);
    }

    void ApplyModeLayout()
    {
        if (_modeCard == null || _modeTitle == null || _modeRow == null) return;
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        float width = viewport.X;
        float height = LayoutBandHeight(viewport);
        bool compact = width < 900f || height < 620f;
        _compactModes = compact;
        if (_modeCard != null) _modeCard.Visible = true;
        _modeTitle.AddThemeFontSizeOverride("font_size", compact ? 26 : 36);
        float cardWidth = compact ? Math.Clamp(width * .18f, 126f, 176f) : Math.Clamp(width * .15f, 176f, 204f);
        float cardHeight = compact ? Math.Clamp(height * .28f, 170f, 230f) : Math.Clamp(height * .31f, 240f, 280f);
        float cardX = compact ? Math.Clamp(width * .035f, 12f, 28f) : Math.Clamp(width * .055f, 40f, 90f);
        float cardY = compact ? Math.Max(92f, height * .24f) : Math.Max(190f, height * .29f);
        _modeCard!.Position = new Vector2(cardX, cardY);
        _modeCard.Size = new Vector2(cardWidth, cardHeight);
        _modeCard.CustomMinimumSize = new Vector2(cardWidth, cardHeight);
        _modeCard.PivotOffset = new Vector2(cardWidth * .5f, cardHeight * .5f);

        float titleX = Math.Max(18f, width * .04f);
        _modeTitle.Position = compact ? new Vector2(16f, 14f) : new Vector2(titleX, Math.Max(56f, height * .08f));
        _modeTitle.Size = new Vector2(Math.Max(150f, width - titleX - 18f), compact ? 38f : 52f);

        bool stacked = width < 650f;
        float rowY = compact ? (height < 420f ? 96f : 112f) : Math.Clamp(height * .30f, 230f, 275f);
        float detailGap = 24f;
        float detailWidth;
        float detailX;
        float rowX;
        float rowWidth;
        float rowHeight;
        if (stacked)
        {
            rowX = 16f;
            rowWidth = Math.Max(220f, width - 32f);
            // Reserve a real band for the detail panel. The previous fixed
            // percentage let two cards plus the detail panel run below the
            // viewport on 520px-tall windows.
            float detailReserve = height < 420f ? 92f : 136f;
            rowHeight = Math.Clamp(height - rowY - detailReserve - 14f, height < 420f ? 124f : 176f, 236f);
            detailX = 16f;
            detailWidth = Math.Max(180f, width - 32f);
        }
        else
        {
            rowX = Math.Max(cardX + cardWidth + 18f, width * .25f);
            detailWidth = Math.Clamp(width * .23f, 210f, 300f);
            detailX = width - detailWidth - 22f;
            rowWidth = Math.Max(220f, detailX - rowX - detailGap);
            rowHeight = compact ? Math.Max(1f, height - rowY - 18f) : Math.Clamp(height * .48f, 300f, 380f);
        }
        float modeGap = compact ? 14f : 28f;
        float modeCardHeight = stacked ? Math.Clamp((rowHeight - modeGap) * .5f, height < 400f ? 58f : 92f, 180f) : Math.Clamp(rowHeight, 250f, 340f);
        float modeCardWidth = stacked ? rowWidth : Math.Max(128f, (rowWidth - modeGap) * .5f);
        int modeIndex = 0;
        foreach (Node child in _modeRow.GetChildren())
        {
            if (child is Control mode)
            {
                int column = stacked ? 0 : modeIndex;
                int rowIndex = stacked ? modeIndex : 0;
                mode.Position = new Vector2(column * (modeCardWidth + modeGap), rowIndex * (modeCardHeight + modeGap));
                mode.CustomMinimumSize = new Vector2(modeCardWidth, modeCardHeight);
                mode.Size = new Vector2(modeCardWidth, modeCardHeight);
                mode.SetMeta("mode_base_position", mode.Position);
                var visual = _modeVisuals.TryGetValue(mode, out var mappedVisual) ? mappedVisual : mode;
                visual.Position = Vector2.Zero;
                visual.Size = mode.Size;
                visual.CustomMinimumSize = mode.CustomMinimumSize;
                foreach (Node nested in visual.GetChildren())
                {
                    if (nested is Control box && nested.Name == "ModeContent")
                    {
                        box.Position = new Vector2(18f, 16f);
                        box.Size = new Vector2(Math.Max(1f, modeCardWidth - 36f), Math.Max(1f, modeCardHeight - 32f));
                        box.CustomMinimumSize = Vector2.Zero;
                        var controls = box.GetChildren().OfType<Control>().ToList();
                        float innerWidth = Math.Max(1f, modeCardWidth - 36f);
                        float titleHeight = compact ? 30f : 44f;
                        float subHeight = compact ? 22f : 28f;
                        float summaryHeight = compact ? 0f : 48f;
                        float descriptionHeight = compact ? 0f : 76f;
                        float top = 0f;
                        for (int itemIndex = 0; itemIndex < controls.Count; itemIndex++)
                        {
                            var item = controls[itemIndex];
                            item.SizeFlagsHorizontal = SizeFlags.Fill;
                            item.Position = new Vector2(0f, top);
                            if (item is Button button)
                            {
                                float buttonHeight = compact ? 30f : 42f;
                                float buttonWidth = Math.Min(190f, innerWidth);
                                button.Position = new Vector2((innerWidth - buttonWidth) * .5f, Math.Max(0f, box.Size.Y - buttonHeight));
                                button.CustomMinimumSize = new Vector2(buttonWidth, buttonHeight);
                                button.Size = new Vector2(buttonWidth, buttonHeight);
                                continue;
                            }
                            if (item is not Label label) continue;
                            label.MouseFilter = MouseFilterEnum.Ignore;
                            label.Visible = !compact || itemIndex < 2;
                            int fontSize = compact ? (itemIndex == 0 ? 20 : 12) : itemIndex == 0 ? 29 : itemIndex == 1 ? 16 : 14;
                            label.AddThemeFontSizeOverride("font_size", fontSize);
                            float itemHeight = itemIndex switch
                            {
                                0 => titleHeight,
                                1 => subHeight,
                                2 => summaryHeight,
                                _ => descriptionHeight,
                            };
                            label.Size = new Vector2(innerWidth, itemHeight);
                            label.CustomMinimumSize = new Vector2(1f, itemHeight);
                            label.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
                            top += itemHeight + (compact ? 4f : 8f);
                        }
                    }
                }
                modeIndex++;
            }
        }
        _modeRow.Position = new Vector2(rowX, rowY);
        _modeRow.Size = new Vector2(rowWidth, rowHeight);
        if (_modeDetail != null)
        {
            float detailY = stacked ? rowY + rowHeight + 10f : rowY;
            float detailHeight = stacked ? Math.Clamp(height - detailY - 8f, 76f, 180f) : compact ? Math.Clamp(rowHeight, 170f, 300f) : Math.Clamp(rowHeight, 250f, 360f);
            _modeDetail.Position = new Vector2(detailX, detailY);
            _modeDetail.SetMeta("mode_detail_base_position", _modeDetail.Position);
            _modeDetail.Size = new Vector2(detailWidth, detailHeight);
            _modeDetail.CustomMinimumSize = new Vector2(detailWidth, detailHeight);
            var box = _modeDetail.GetNodeOrNull<VBoxContainer>("ModeDetailBox");
            if (box != null)
            {
                box.Size = new Vector2(Math.Max(120f, detailWidth - 24f), Math.Max(80f, detailHeight - 20f));
                box.CustomMinimumSize = Vector2.Zero;
                box.AddThemeConstantOverride("separation", compact ? 5 : 9);
                for (int i = 0; i < box.GetChildCount(); i++)
                    if (box.GetChild(i) is Label label)
                    {
                        float labelHeight = i == 0 ? 34f : i == 1 ? 22f : Math.Max(86f, detailHeight - 88f);
                        label.Size = new Vector2(Math.Max(120f, detailWidth - 24f), labelHeight);
                        label.CustomMinimumSize = new Vector2(Math.Max(120f, detailWidth - 24f), labelHeight);
                        label.SizeFlagsVertical = i == 2 ? SizeFlags.ExpandFill : SizeFlags.Fill;
                        label.AddThemeFontSizeOverride("font_size", i == 0 ? compact ? 18 : 22 : compact ? 11 : 14);
                    }
            }
        }
    }

    async void RevealModes(Control overlay, ColorRect wash, Control card, Control title, Control row,
        Vector2 cardTarget, Vector2 titleTarget)
    {
        var cover = CreateTween();
        cover.TweenInterval(.24f);
        await ToSignal(cover, Tween.SignalName.Finished);
        if (_overlay != overlay) return;

        // Phase 1: reveal the emblem at the exact center and let it settle.
        var cardIn = CreateTween();
        cardIn.TweenProperty(card, "modulate:a", 1f, .58f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        cardIn.Parallel().TweenProperty(card, "scale", Vector2.One, .64f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        await ToSignal(cardIn, Tween.SignalName.Finished);
        if (_overlay != overlay) return;

        await ToSignal(GetTree().CreateTimer(.2), SceneTreeTimer.SignalName.Timeout);
        if (_overlay != overlay) return;

        // Phase 2: only after the centered reveal has completed, move the
        // emblem to its left-side resting place.
        var cardTravel = CreateTween();
        cardTravel.SetParallel();
        cardTravel.TweenProperty(card, "position", cardTarget, .86f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        cardTravel.TweenProperty(wash, "modulate:a", 0f, .86f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        await ToSignal(cardTravel, Tween.SignalName.Finished);
        if (_overlay != overlay) return;

        // Phase 3: bring the title and two mode choices into the cleared center.
        _modeRevealTween = CreateTween();
        var reveal = _modeRevealTween;
        reveal.SetParallel();
        reveal.TweenProperty(title, "modulate:a", 1f, .48f).SetDelay(.08f).SetTrans(Tween.TransitionType.Cubic);
        reveal.TweenProperty(title, "position", titleTarget, .58f).SetDelay(.06f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        int modeIndex = 0;
        foreach (Node node in row.GetChildren())
        {
            if (node is not Control mode) continue;
            var basePosition = mode.HasMeta("mode_base_position") ? (Vector2)mode.GetMeta("mode_base_position") : mode.Position;
            reveal.TweenProperty(mode, "position", basePosition, .76f)
                .SetDelay(.20f + modeIndex * .12f).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            reveal.TweenProperty(mode, "modulate:a", 1f, .52f)
                .SetDelay(.12f + modeIndex * .12f).SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
            reveal.TweenProperty(mode, "scale", Vector2.One, .68f)
                .SetDelay(.20f + modeIndex * .12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            modeIndex++;
        }
        await ToSignal(reveal, Tween.SignalName.Finished);
        if (_overlay != overlay) return;

        // A quiet hold separates the reveal from interaction and makes the
        // hover affordance readable instead of racing the entrance animation.
        await ToSignal(GetTree().CreateTimer(.12), SceneTreeTimer.SignalName.Timeout);
        if (_overlay != overlay) return;

        _modeRevealTween = null;
        ApplyModeLayout();
        _modesReady = true;
    }

    void ShowSettings()
    {
        CloseOverlay(); var o = new Control(); Full(o); _overlay = o; AddChild(o);
        var shade = new ColorRect { Color = new Color(.02f, .01f, .06f, .7f) }; Full(shade); o.AddChild(shade);
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        float panelWidth = Math.Clamp(viewport.X - 32f, 280f, 430f);
        float panelHeight = Math.Clamp(viewport.Y - 32f, 230f, 300f);
        var p = Panel(new Color(.12f, .08f, .24f, .98f), new Color(.64f, .46f, .92f));
        p.CustomMinimumSize = new Vector2(panelWidth, panelHeight);
        p.Size = new Vector2(panelWidth, panelHeight);
        _settingsPanel = p;
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; v.AddThemeConstantOverride("separation", 12);
        v.AddChild(Text("设置", 28, Gold)); v.AddChild(Text("当前设置仅在本次运行中生效", 14, new Color(.82f, .78f, .92f)));
        int buttonWidth = (int)Math.Clamp(panelWidth - 48f, 220f, 300f);
        var speed = Button($"AI 思考速度：{(_fastAi ? "快速" : "标准")}", new Color(.3f, .2f, .52f), buttonWidth, 46); speed.Pressed += () => { _fastAi = !_fastAi; ShowSettings(); }; v.AddChild(speed);
        var close = Button("关闭", new Color(.25f, .16f, .36f), 160, 40); close.Pressed += CloseOverlay; v.AddChild(close);
        p.AddChild(v); var c = new CenterContainer(); Full(c); c.AddChild(p); o.AddChild(c);
    }

    void AddMode(Control row, bool simple)
    {
        var p = Panel(simple ? new Color(.37f, .26f, .7f) : new Color(.18f, .28f, .58f), simple ? new Color(.86f, .7f, 1f) : new Color(.46f, .76f, 1f));
        p.CustomMinimumSize = Vector2.Zero;
        p.Modulate = Colors.White;
        p.MouseFilter = MouseFilterEnum.Ignore;
        var v = new Control { Name = "ModeContent", MouseFilter = MouseFilterEnum.Ignore };
        v.Position = new Vector2(18f, 16f);
        v.AddChild(Text(simple ? "简易模式" : "进阶模式", 27)); v.AddChild(Text(simple ? "3 人 · 5 个流派" : "6 人 · 9 个流派 · 角色", 15, new Color(.88f, .9f, 1f)));
        var summary = Text(simple ? "12 种象征\n无相性冲突，适合第一次开局。" : "24 种象征\n角色被动、相性不合与必杀技。", 14, new Color(.9f, .86f, .98f));
        summary.MouseFilter = MouseFilterEnum.Ignore;
        summary.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        summary.SizeFlagsHorizontal = SizeFlags.Fill;
        v.AddChild(summary);
        var description = Text(simple
            ? "适合第一次游玩：规则直观，5 个流派没有相性冲突，重点熟悉抽牌、构筑和目标选择。"
            : "完整体验：6 名角色各有被动，9 个流派拥有相性不合、冲突和必杀，构筑取舍更丰富。", 13, new Color(.98f, .92f, 1f));
        description.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        description.MouseFilter = MouseFilterEnum.Ignore;
        description.Visible = true;
        description.Modulate = new Color(1, 1, 1, 0);
        summary.Modulate = Colors.White;
        description.CustomMinimumSize = new Vector2(1, 72);
        description.SizeFlagsHorizontal = SizeFlags.Fill;
        v.AddChild(description);
        foreach (Node child in v.GetChildren())
            if (child is Control control) control.MouseFilter = MouseFilterEnum.Ignore;
        var go = Button("选择", simple ? new Color(.56f, .35f, .9f) : new Color(.25f, .48f, .8f), 190, 42); go.Pressed += () => Transition(simple); v.AddChild(go);
        p.AddChild(v);
        var hit = new Control { Name = simple ? "SimpleModeHit" : "AdvancedModeHit", MouseFilter = MouseFilterEnum.Stop, CustomMinimumSize = Vector2.Zero };
        hit.AddChild(p);
        hit.SetMeta("mode_visual", p);
        row.AddChild(hit);
        summary.Name = "ModeSummary";
        description.Name = "ModeDescription";
        _modeLabels[hit] = (summary, description);
        _modeVisuals[hit] = p;
        hit.MouseEntered += () =>
        {
            if (!_modesReady) return;
            _modeHoverSerial++;
            if (_activeModeCard != null && _activeModeCard != hit && _modeLabels.TryGetValue(_activeModeCard, out var previousLabels))
            {
                var previousVisual = _modeVisuals.TryGetValue(_activeModeCard, out var mappedPrevious) ? mappedPrevious : _activeModeCard;
                TweenModeCard(_activeModeCard, previousVisual, false, previousLabels.Summary, previousLabels.Description);
            }
            description.Text = simple
                ? "无相性冲突 · 规则直观\n抽牌、构筑、施法，快速熟悉回合节奏。"
                : "角色被动 · 必杀技 · 相性冲突\n目标选择更复杂，构筑取舍更丰富。";
            ShowModeDetail(simple);
            _activeModeCard = hit;
            TweenModeCard(hit, p, true, summary, description);
        };
        hit.MouseExited += async () =>
        {
            if (!_modesReady) return;
            int serial = ++_modeHoverSerial;
            await ToSignal(GetTree().CreateTimer(.22), SceneTreeTimer.SignalName.Timeout);
            if (!_modesReady || serial != _modeHoverSerial || hit.GetGlobalRect().HasPoint(GetGlobalMousePosition()) || PointerWithinModeDetail()) return;
            if (_activeModeCard == hit)
            {
                if (!PointerWithinModeDetail())
                {
                    _activeModeCard = null;
                    HideModeDetail();
                }
            }
            TweenModeCard(hit, p, false, summary, description);
        };
    }

    bool PointerWithinModeDetail() => _modeDetail != null && _modeDetail.GetGlobalRect().HasPoint(GetGlobalMousePosition());

    bool PointerOverAnyModeCard()
    {
        if (_modeRow == null) return false;
        var mouse = GetGlobalMousePosition();
        return _modeRow.GetChildren().OfType<Control>().Any(card => card.GetGlobalRect().HasPoint(mouse));
    }

    async void OnModeDetailExited()
    {
        int serial = ++_modeHoverSerial;
        await ToSignal(GetTree().CreateTimer(.18), SceneTreeTimer.SignalName.Timeout);
        if (!_modesReady || serial != _modeHoverSerial || PointerWithinModeDetail() || PointerOverAnyModeCard()) return;
        if (_activeModeCard != null && _modeLabels.TryGetValue(_activeModeCard, out var labels))
        {
            var visual = _modeVisuals.TryGetValue(_activeModeCard, out var mappedVisual) ? mappedVisual : _activeModeCard;
            TweenModeCard(_activeModeCard, visual, false, labels.Summary, labels.Description);
        }
        _activeModeCard = null;
        HideModeDetail();
    }

    void TweenModeCard(Control hit, Control visual, bool hovered, Label summary, Label description)
    {
        if (hit.HasMeta("mode_hovered") && (bool)hit.GetMeta("mode_hovered") == hovered)
            return;
        hit.SetMeta("mode_hovered", hovered);
        if (_modeHoverTweens.TryGetValue(hit, out var oldTween))
            oldTween.Kill();
        visual.PivotOffset = visual.Size * .5f;
        var tween = CreateTween();
        tween.SetParallel();
        float scale = hovered ? (_compactModes ? 1.075f : 1.14f) : 1f;
        float lift = hovered ? (_compactModes ? 7f : 14f) : 0f;
        float duration = hovered ? .38f : .32f;
        tween.TweenProperty(visual, "scale", new Vector2(scale, scale), duration)
            .SetTrans(Tween.TransitionType.Quart).SetEase(hovered ? Tween.EaseType.Out : Tween.EaseType.InOut);
        tween.TweenProperty(visual, "position", new Vector2(0, lift), duration)
            .SetTrans(Tween.TransitionType.Quart).SetEase(hovered ? Tween.EaseType.Out : Tween.EaseType.InOut);
        tween.TweenProperty(summary, "modulate:a", hovered ? 0f : 1f, hovered ? .2f : .18f)
            .SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(description, "modulate:a", hovered ? 1f : 0f, hovered ? .24f : .16f)
            .SetTrans(Tween.TransitionType.Cubic);
        _modeHoverTweens[hit] = tween;
    }

    void ShowModeDetail(bool simple)
    {
        if (_modeDetail == null) return;
        var box = _modeDetail.GetNodeOrNull<VBoxContainer>("ModeDetailBox");
        if (box == null || box.GetChildCount() < 3) return;
        var title = box.GetChild<Label>(0);
        var sub = box.GetChild<Label>(1);
        var body = box.GetChild<Label>(2);
        title.Text = simple ? "简易模式" : "进阶模式";
        sub.Text = simple ? "3 名玩家 · 12 种象征 · 5 个流派" : "6 名玩家 · 24 种象征 · 9 个流派";
        body.Text = simple
            ? "推荐第一次游玩\n\n• 3 名玩家 · 12 种象征 · 5 个流派\n• 无相性冲突，牌面关系更直观\n• 每回合：抽牌 → 选流派 → 构筑 → 选目标 → 结算\n• 重点熟悉资源、目标与回合节奏"
            : "完整规则体验\n\n• 6 名角色 · 24 种象征 · 9 个流派\n• 角色被动、必杀技、相性不合与流派冲突\n• 部分魔法支持多目标和连锁效果\n• 构筑取舍更复杂，适合熟悉基础规则后游玩";
        bool changed = !_modeDetailSimple.HasValue || _modeDetailSimple.Value != simple;
        _modeDetailSimple = simple;
        _modeDetailTween?.Kill();
        var basePosition = _modeDetail.HasMeta("mode_detail_base_position")
            ? (Vector2)_modeDetail.GetMeta("mode_detail_base_position")
            : _modeDetail.Position;
        if (!changed && _modeDetail.Modulate.A > .98f)
            return;
        _modeDetail.Position = basePosition + new Vector2(14f, 0);
        _modeDetailTween = CreateTween();
        _modeDetailTween.SetParallel();
        _modeDetailTween.TweenProperty(_modeDetail, "position:x", _modeDetail.Position.X - 14f, .34f)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        _modeDetailTween.TweenProperty(_modeDetail, "modulate:a", 1f, .28f)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
    }

    void HideModeDetail()
    {
        if (_modeDetail == null) return;
        _modeDetailTween?.Kill();
        _modeDetailTween = CreateTween();
        _modeDetailTween.TweenProperty(_modeDetail, "modulate:a", 0f, .16f)
            .SetTrans(Tween.TransitionType.Quart);
        _modeDetailSimple = null;
    }

    async void Transition(bool simple)
    {
        _simple = simple; if (_overlay == null || !_modesReady) return;
        _modesReady = false;
        var overlay = _overlay;
        _modeRevealTween?.Kill();
        _modeDetailTween?.Kill();
        foreach (var tween in _modeHoverTweens.Values.ToList()) tween.Kill();
        var white = new ColorRect { Color = Colors.White, Modulate = new Color(1, 1, 1, 0), MouseFilter = MouseFilterEnum.Ignore, ZIndex = 100 };
        Full(white); overlay.AddChild(white);
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        var page = _modePageContent;
        if (page == null) return;
        var t = CreateTween(); t.SetParallel();
        if (_modeBackdrop != null)
            t.TweenProperty(_modeBackdrop, "position:x", -viewport.X - 160f, .48f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        if (_modeArt != null)
            t.TweenProperty(_modeArt, "position:x", -viewport.X - 160f, .48f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        t.TweenProperty(page, "position:x", -viewport.X - 160f, .48f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        t.TweenProperty(white, "modulate:a", 1f, .62f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        await ToSignal(t, Tween.SignalName.Finished);
        if (_overlay != overlay || !GodotObject.IsInstanceValid(overlay)) return;
        StartGame(simple);
    }

    void StartGame(bool simple)
    {
        _simple = simple; _engine = new GameEngine(simple ? RuleSets.CreateSimple() : RuleSets.CreateAdvanced(), simple ? 3 : 6, 0);
        _aiBusy = false; _building = false; _pending = null; _firstTarget = null; _extraTarget = false; _useUltimate = false; _targeting = false; _forcedPassThisTurn = false; Clear(); BuildGame(); Refresh(true); RevealGame(); AdvanceAiAsync();
    }

    void BuildGame()
    {
        _board = new BoardArt { Engine = _engine, MouseFilter = MouseFilterEnum.Ignore }; Full(_board); AddChild(_board);
        var top = new HBoxContainer { Position = new Vector2(20, 16), Size = new Vector2(1120, 56) };
        _topBar = top;
        var logo = Text("象征魔术师", 22, Gold); logo.HorizontalAlignment = HorizontalAlignment.Left; logo.SizeFlagsHorizontal = SizeFlags.ExpandFill; _logoLabel = logo; top.AddChild(logo);
        _round = Text("", 22); _round.CustomMinimumSize = new Vector2(190, 44); top.AddChild(_round);
        _turn = Text("", 15, new Color(.88f, .84f, 1f)); _turn.CustomMinimumSize = new Vector2(300, 44); top.AddChild(_turn);
        var back = Button("主菜单", new Color(.16f, .12f, .27f), 110, 42); back.Pressed += BuildMenu; _backButton = back; top.AddChild(back); AddChild(top);
        // Keep the build state modal: the dim layer catches background clicks while
        // the hand, action buttons, and fixed HUD remain above it and interactive.
        _buildDim = new ColorRect { Name = "BuildDim", Color = new Color(.04f, .02f, .1f, .68f), MouseFilter = MouseFilterEnum.Stop, Visible = false };
        Full(_buildDim); AddChild(_buildDim);
        _handLayer = new Control { Position = new Vector2(70, 590), Size = new Vector2(1010, 150) }; AddChild(_handLayer);
        var action = new HBoxContainer { Position = new Vector2(390, 748), Size = new Vector2(390, 56) }; _actionBar = action; action.AddThemeConstantOverride("separation", 14); AddChild(action);
        _construct = Button("构筑魔法", Violet, 180, 54); _construct.Pressed += ToggleBuild; action.AddChild(_construct);
        _pass = Button("Pass", new Color(.27f, .16f, .4f), 150, 54); _pass.Pressed += Pass; action.AddChild(_pass);
        _hint = Text("悬停查看象征，点击构筑后选择卡牌。", 14, new Color(.84f, .78f, .96f)); _hint.Position = new Vector2(24, 790); _hint.Size = new Vector2(350, 60); _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart; AddChild(_hint);
        var health = Panel(new Color(.1f, .06f, .2f, .94f), new Color(.58f, .42f, .86f));
        health.Position = new Vector2(390, 806); health.CustomMinimumSize = new Vector2(390, 48); health.Size = new Vector2(390, 48);
        var healthBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        healthBox.AddThemeConstantOverride("separation", 1);
        _playerHpText = Text("HP 0/0", 12, new Color(.94f, .9f, 1f));
        healthBox.AddChild(_playerHpText);
        var human = _engine?.Players[0];
        _playerHpBar = new ProgressBar { MinValue = 0, MaxValue = human?.MaxHp ?? 1, Value = human?.Hp ?? 1, ShowPercentage = false, CustomMinimumSize = new Vector2(350, 16), Size = new Vector2(350, 16) };
        _hpTweenTarget = human?.Hp ?? 1;
        _playerHpBar.AddThemeStyleboxOverride("background", Style(new Color(.035f, .025f, .08f), 6));
        _playerHpBar.AddThemeStyleboxOverride("fill", Style(new Color(.9f, .24f, .4f), 6));
        healthBox.AddChild(_playerHpBar);
        health.AddChild(healthBox); _healthPanel = health; AddChild(health);

        var hud = Panel(new Color(.1f, .06f, .2f, .92f), new Color(.58f, .42f, .86f)); hud.Position = new Vector2(790, 748); hud.CustomMinimumSize = new Vector2(390, 106); hud.Size = new Vector2(390, 106);
        _playerHudPanel = hud;
        _playerHud = Text("", 13, new Color(.9f, .86f, 1f)); _playerHud.HorizontalAlignment = HorizontalAlignment.Left; _playerHud.AutowrapMode = TextServer.AutowrapMode.WordSmart; hud.AddChild(_playerHud); AddChild(hud);
        ApplyResponsiveLayout();
    }

    void ApplyResponsiveLayout()
    {
        if (_engine == null || Size.X < 320 || Size.Y < 320) return;
        float width = Size.X;
        float height = Size.Y;
        bool ultraCompact = height < 470f;
        bool sixPlayerLayout = _engine.Players.Count > 3;
        bool compactSixLayout = _engine.Players.Count > 3 && height < 560f;
        bool narrowStack = width < 620f;
        float horizontalMargin = Math.Clamp(width * .02f, 16f, 28f);
        float handWidth = Math.Max(300f, width - horizontalMargin * 2f);
        float handHeight = sixPlayerLayout && !ultraCompact
            ? height < 620f ? 112f : 154f
            : compactSixLayout ? 100f : ResponsiveHandHeight(height);
        float handY = sixPlayerLayout && !ultraCompact
            ? Math.Max(150f, height - (height < 620f ? 245f : 320f))
            : !ultraCompact && height >= 620f
                ? Math.Max(220f, height - 320f)
                : ResolvedHandY(width, height);
        if (_handLayer != null)
        {
            _handLayer.Position = new Vector2(horizontalMargin, handY);
            _handLayer.Size = new Vector2(handWidth, handHeight);
        }

        float actionWidth = Math.Clamp(width * .34f, 300f, 390f);
        float actionX = Math.Max(horizontalMargin, (width - actionWidth) * .5f);
        float actionHeight = ultraCompact ? 40f : 56f;
        float healthHeight = ultraCompact ? 32f : 48f;
        float actionY = ultraCompact
            ? height - actionHeight - healthHeight - 8f
            : Math.Max(handY + handHeight + 8f, height - 112f);
        float hudWidth = sixPlayerLayout
            ? Math.Clamp(width * .24f, 240f, 320f)
            : Math.Clamp(width * .31f, 270f, 390f);
        const float panelGap = 18f;
        float rightHudX = width - hudWidth - horizontalMargin;
        bool wideEnoughForOriginalRow = sixPlayerLayout
            ? !narrowStack && width >= 700f
            : !narrowStack && actionX + actionWidth + panelGap + hudWidth <= width - horizontalMargin;
        float hudX;
        if (narrowStack)
        {
            hudX = horizontalMargin;
        }
        else if (wideEnoughForOriginalRow && !sixPlayerLayout)
        {
            hudX = rightHudX;
        }
        else if (sixPlayerLayout)
        {
            hudX = horizontalMargin;
        }
        else
        {
            float groupWidth = actionWidth + panelGap + hudWidth;
            float groupX = Math.Max(horizontalMargin, (width - groupWidth) * .5f);
            actionX = groupX;
            hudX = groupX + actionWidth + panelGap;
        }
        bool compactBottom = !wideEnoughForOriginalRow;
        float actionGap = width < 600f ? 8f : 14f;
        float buttonArea = Math.Max(220f, actionWidth - actionGap);
        float constructWidth = buttonArea * .53f;
        float passWidth = buttonArea - constructWidth;
        if (_actionBar != null)
        {
            _actionBar.AddThemeConstantOverride("separation", (int)actionGap);
            if (_construct != null)
            {
                _construct.CustomMinimumSize = new Vector2(constructWidth, ultraCompact ? 40f : 54f);
                _construct.Size = new Vector2(constructWidth, ultraCompact ? 40f : 54f);
            }
            if (_pass != null)
            {
                _pass.CustomMinimumSize = new Vector2(passWidth, ultraCompact ? 40f : 54f);
                _pass.Size = new Vector2(passWidth, ultraCompact ? 40f : 54f);
            }
        }
        if (compactBottom && !sixPlayerLayout)
        {
            // Keep the hand/action stack in the same resolved geometry used by the board.
            handY = ResolvedHandY(width, height);
            if (_handLayer != null)
                _handLayer.Position = new Vector2(horizontalMargin, handY);
        }
        if (_actionBar != null)
        {
            _actionBar.Position = new Vector2(actionX, actionY);
            _actionBar.Size = new Vector2(actionWidth, actionHeight);
        }
        if (_healthPanel != null)
        {
            float healthY = ultraCompact ? actionY + actionHeight + 4f : Math.Min(height - 54f, actionY + 58f);
            _healthPanel.Position = new Vector2(actionX, healthY);
            _healthPanel.Size = new Vector2(actionWidth, healthHeight);
            _healthPanel.CustomMinimumSize = new Vector2(actionWidth, healthHeight);
            if (_playerHpBar != null)
            {
                _playerHpBar.CustomMinimumSize = new Vector2(Math.Max(120f, actionWidth - 28f), ultraCompact ? 10f : 16f);
                _playerHpBar.Size = new Vector2(Math.Max(120f, actionWidth - 28f), ultraCompact ? 10f : 16f);
            }
        }
        if (_playerHudPanel != null)
        {
            bool compactSixHud = compactSixLayout && height >= 480f;
            bool sixHud = sixPlayerLayout && !ultraCompact;
            bool showPlayerHud = sixHud || (compactSixLayout ? compactSixHud : !ultraCompact);
            float hudHeight = sixHud ? 58f : compactSixHud ? 16f : ultraCompact ? 34f : narrowStack ? 78f : 106f;
            float hudY = sixHud
                ? (narrowStack ? actionY - hudHeight - 8f : actionY)
                : compactSixHud ? handY + handHeight + 2f : ultraCompact ? 62f : narrowStack ? 76f : actionY;
            _playerHudPanel.Visible = showPlayerHud;
            bool fullWidthHud = compactSixHud || (narrowStack && !sixHud);
            _playerHudPanel.Position = new Vector2(sixHud || compactSixHud ? horizontalMargin : Math.Max(horizontalMargin, hudX), hudY);
            _playerHudPanel.Size = new Vector2(fullWidthHud ? width - horizontalMargin * 2f : hudWidth, hudHeight);
            _playerHudPanel.CustomMinimumSize = new Vector2(fullWidthHud ? width - horizontalMargin * 2f : hudWidth, hudHeight);
            if (_playerHud != null)
            {
                _playerHud.CustomMinimumSize = Vector2.Zero;
                _playerHud.SizeFlagsHorizontal = SizeFlags.Fill;
                _playerHud.SizeFlagsVertical = SizeFlags.Fill;
                _playerHud.ClipText = true;
            }
            _playerHud?.AddThemeFontSizeOverride("font_size", sixHud || compactSixHud || ultraCompact ? 10 : 13);
        }
        if (_hint != null)
        {
            _hint.Visible = !ultraCompact && !_targeting && !sixPlayerLayout;
            if (ultraCompact)
            {
                _hint.Position = new Vector2(0, 0);
                _hint.Size = Vector2.Zero;
            }
            else if (compactBottom)
            {
                float hintWidth = Math.Min(width - horizontalMargin * 2f, 520f);
                _hint.Position = new Vector2((width - hintWidth) * .5f, actionY - 50f);
                _hint.Size = new Vector2(hintWidth, 42f);
            }
            else
            {
                float hintWidth = Math.Max(240f, Math.Min(350f, actionX - horizontalMargin - 18f));
                _hint.Position = new Vector2(horizontalMargin, Math.Min(height - 70f, actionY + 42f));
                _hint.Size = new Vector2(hintWidth, 62f);
            }
        }
        if (_topBar != null)
        {
            _topBar.Position = new Vector2(horizontalMargin, 16f);
            _topBar.Size = new Vector2(Math.Max(0f, width - horizontalMargin * 2f), narrowStack ? 44f : 56f);
            bool compactTop = width < 700f || ultraCompact;
            if (_logoLabel != null)
            {
                _logoLabel.Visible = !compactTop;
                _logoLabel.CustomMinimumSize = new Vector2(compactTop ? 0f : 120f, 44f);
                _logoLabel.Size = new Vector2(compactTop ? 0f : 120f, 44f);
            }
            if (_round != null)
            {
                _round.CustomMinimumSize = new Vector2(compactTop ? 70f : 190f, 44f);
                _round.Size = new Vector2(compactTop ? 70f : 190f, 44f);
                _round.AddThemeFontSizeOverride("font_size", compactTop ? 13 : 22);
            }
            if (_turn != null)
            {
                _turn.CustomMinimumSize = new Vector2(compactTop ? 124f : 300f, 44f);
                _turn.Size = new Vector2(compactTop ? 124f : 300f, 44f);
                _turn.AddThemeFontSizeOverride("font_size", compactTop ? 11 : 15);
            }
            if (_backButton != null)
            {
                _backButton.CustomMinimumSize = new Vector2(compactTop ? 76f : 110f, 42f);
                _backButton.Size = new Vector2(compactTop ? 76f : 110f, 42f);
            }
        }
        ApplyCardMetrics();
        UpdatePlayerHudText();
        _board?.QueueRedraw();
    }

    void ApplyCardMetrics()
    {
        if (_cards.Count == 0)
            return;
        int width = (int)CardWidth();
        int height = (int)CardHeight();
        foreach (var card in _cards)
        {
            card.CustomMinimumSize = new Vector2(width, height);
            card.Size = new Vector2(width, height);
            card.PivotOffset = new Vector2(width * .5f, height * .5f);
            card.AddThemeFontSizeOverride("font_size", CardWidth() <= 60f ? 9 : CardWidth() < 100f ? 11 : 14);
            foreach (Node child in card.GetChildren())
            {
                if (child is not VBoxContainer content)
                    continue;
                content.OffsetLeft = 8f; content.OffsetTop = 10f;
                content.OffsetRight = -8f; content.OffsetBottom = -10f;
                content.CustomMinimumSize = new Vector2(Math.Max(1, width - 16), Math.Max(1, height - 20));
                content.AddThemeConstantOverride("separation", width < 80 ? 1 : 4);
                foreach (Node textNode in content.GetChildren())
                {
                    if (textNode is not Label label)
                        continue;
                    bool title = label.Name == "CardName";
                    label.CustomMinimumSize = new Vector2(Math.Max(1, width - 16), title ? width <= 60 ? 14 : 24 : width < 80 ? 0 : Math.Max(24f, height * .34f));
                    label.AddThemeFontSizeOverride("font_size", width <= 60 ? (title ? 9 : 0) : width < 100 ? (title ? 11 : 8) : title ? 17 : 11);
                    if (!title)
                        label.Visible = width >= 80;
                }
            }
        }
        if (!_handDealing)
            UpdateCardLayout(false);
    }

    void RevealGame()
    {
        var flash = new ColorRect { Color = Colors.White, MouseFilter = MouseFilterEnum.Ignore };
        Full(flash); AddChild(flash);
        var t = CreateTween(); t.TweenProperty(flash, "modulate:a", 0f, .55f).SetTrans(Tween.TransitionType.Quad); t.TweenCallback(Callable.From(() => flash.QueueFree()));
    }

    void Refresh(bool startTurn = false)
    {
        if (_engine == null) return;
        if (startTurn && _engine.CurrentPlayer.IsHuman)
            _forcedPassThisTurn = _engine.StartCurrentTurn().ForcedPass;
        else if (!_engine.CurrentPlayer.IsHuman)
            _forcedPassThisTurn = false;
        _board?.QueueRedraw(); _round!.Text = $"第 {_engine.Round}/{_engine.Rules.RoundsLimit} 轮";
        _turn!.Text = _engine.GameOver
            ? "对局结束"
            : _engine.CurrentPlayer.IsHuman ? "当前行动：玩家" : $"当前行动：{_engine.CurrentPlayer.Name}";
        var me = _engine.Players[0]; var states = StatusBadges(me).Select(s => s.Text).ToList(); if (me.UsedUltimate) states.Add("必杀已用");
        if (_forcedPassThisTurn && !states.Any(s => s.StartsWith("Pass", StringComparison.Ordinal))) states.Add("本回合只能 Pass");
        _playerHpText!.Text = $"生命  {me.Hp}/{me.MaxHp}";
        _playerHpBar!.MaxValue = me.MaxHp;
        double hpValue = Math.Clamp(me.Hp, 0, me.MaxHp);
        if (Math.Abs(_hpTweenTarget - hpValue) > .01)
        {
            _hpTween?.Kill();
            _hpTween = CreateTween();
            _hpTweenTarget = hpValue;
            _hpTween.TweenProperty(_playerHpBar, "value", hpValue, .28)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
        }
        UpdatePlayerHudText();
        if (_handLayer != null) _handLayer.Visible = !_targeting;
        if (_hint != null) _hint.Visible = !_targeting;
        if (_hint != null && !_building && !_targeting)
            _hint.Text = "悬停查看象征，点击构筑后选择卡牌。";
        RenderHand(); bool human = !_engine.GameOver && !_aiBusy && _engine.CurrentPlayer.IsHuman;
        _construct!.Visible = human; _pass!.Visible = human;
        if (_targeting) { _construct!.Visible = false; _pass!.Visible = false; }
        _construct!.Disabled = !human || _building || _engine.CurrentPlayer.NoMagicThisTurn || _forcedPassThisTurn; _pass!.Disabled = !human || _building;
    }

    void UpdatePlayerHudText()
    {
        if (_engine == null || _playerHud == null || _engine.Players.Count == 0)
            return;
        var me = _engine.Players[0];
        var states = StatusBadges(me).Select(s => s.Text).ToList();
        if (me.UsedUltimate) states.Add("必杀已用");
        if (_forcedPassThisTurn && !states.Any(s => s.StartsWith("Pass", StringComparison.Ordinal)))
            states.Add("本回合只能 Pass");
        bool compactSixHud = _engine.Players.Count > 3 && Size.Y >= 480f && Size.Y < 560f;
        if (compactSixHud)
        {
            string status = states.Count == 0 ? "良好" : states[0] + (states.Count > 1 ? $" +{states.Count - 1} 状态" : "");
            _playerHud.Text = $"得分 {me.Score}  ·  击破 {me.KoDealt}/{me.KoTaken}  ·  {status}";
            return;
        }
        _playerHud.Text = $"得分 {me.Score}    击破 {me.KoDealt}    被击破 {me.KoTaken}\n状态  {(states.Count == 0 ? "良好" : string.Join("  ·  ", states))}";
    }

    void RenderHand()
    {
        if (_engine == null || _handLayer == null) return;
        var player = _engine.CurrentPlayer;
        string signature = string.Join("|", player.Hand);
        if (!player.IsHuman)
        {
            _handDealTween?.Kill(); _handDealTween = null; _handDealing = false;
            if (_lastHandWasHuman || _lastHandOwner != player.Idx || _aiHandLabel == null || !GodotObject.IsInstanceValid(_aiHandLabel))
            {
                foreach (Node n in _handLayer.GetChildren().Cast<Node>().ToList()) n.QueueFree();
                _cards.Clear();
                _aiHandLabel = Text("", 18);
                _handLayer.AddChild(_aiHandLabel);
            }
                _aiHandLabel!.Text = $"{player.Name} 手牌 · {player.Hand.Count} 张";
                // Opponent hand counts are already shown in their external
                // seat widgets; never place an AI hand label over the table.
                _aiHandLabel.Visible = false;
            _lastHandSignature = signature;
            _lastHandOwner = player.Idx;
            _lastHandWasHuman = false;
            _hoveredCard = -1;
            return;
        }

        bool handChanged = !_lastHandWasHuman || _lastHandOwner != player.Idx || signature != _lastHandSignature || _cards.Count != player.Hand.Count;
        if (handChanged)
        {
            _handDealTween?.Kill(); _handDealTween = null; _handDealing = false;
            bool animateDeal = signature != _lastHandSignature || !_lastHandWasHuman || _lastHandOwner != player.Idx;
            foreach (Node n in _handLayer.GetChildren().Cast<Node>().ToList()) n.QueueFree();
            _cards.Clear();
            _selected.Clear();
            _aiHandLabel = null;
            _hoveredCard = -1;
            Tween? deal = null;
            if (animateDeal && player.Hand.Count > 0)
            {
                _handDealing = true;
                deal = CreateTween();
                deal.SetParallel();
            }
            for (int i = 0; i < player.Hand.Count; i++)
            {
                var b = MakeCard(player.Hand[i], i);
                b.Position = new Vector2(CardBaseX(i), CardBaseY(i) + (_selected.Contains(i) ? SelectedCardLift() : 0));
                b.Rotation = CardBaseRotation(i);
                b.ZIndex = _selected.Contains(i) ? 2 : 0;
                _handLayer.AddChild(b);
                _cards.Add(b);
                if (animateDeal)
                {
                    b.Modulate = new Color(1, 1, 1, 0);
                    b.Position += new Vector2(0, 42);
                    deal!.TweenProperty(b, "modulate:a", 1f, .18f).SetDelay(i * .035f);
                    deal.TweenProperty(b, "position:y", CardBaseY(i) + (_selected.Contains(i) ? SelectedCardLift() : 0f), .22f)
                        .SetDelay(i * .035f).SetTrans(Tween.TransitionType.Quad);
                }
            }
            if (deal != null)
            {
                _handDealTween = deal;
                deal.Chain().TweenCallback(Callable.From(() =>
                {
                    if (_handDealTween != deal) return;
                    _handDealTween = null;
                    _handDealing = false;
                    UpdateCardLayout(true);
                }));
            }
            _lastHandSignature = signature;
            _lastHandOwner = player.Idx;
            _lastHandWasHuman = true;
        }

        UpdateCardHighlights();
    }

    void UpdateCardHighlights()
    {
        if (_engine == null) return;
        var hand = _engine.CurrentPlayer.Hand;
        var options = _engine.GetPlayOptions(_engine.CurrentPlayer);
        for (int i = 0; i < _cards.Count && i < hand.Count; i++)
        {
            var color = SymbolColor(hand[i]);
            bool selected = _selected.Contains(i);
            bool extendable = _building && !selected && options.Any(o => ContainsCards(o.Cards, _selected.Select(x => hand[x]).Append(hand[i])));
            bool accented = selected || extendable;
            _cards[i].AddThemeStyleboxOverride("normal", Style(extendable ? color.Lightened(.2f) : color, 8, accented ? 2 : 0, accented ? new Color(1f, .78f, .35f, .95f) : Colors.White));
            _cards[i].AddThemeStyleboxOverride("hover", Style(color.Lightened(extendable ? .26f : .14f), 8, accented ? 2 : 1, accented ? new Color(1f, .78f, .35f, .95f) : new Color(1, 1, 1, .35f)));
            _cards[i].AddThemeStyleboxOverride("pressed", Style(color.Darkened(.12f), 8, 1, Gold));
        }
    }

    void UpdateCardLayout(bool animate)
    {
        if (_engine == null || _handDealing) return;
        Tween? tween = null;
        if (animate && _cards.Count > 0)
        {
            tween = CreateTween();
            tween.SetParallel();
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            bool hovered = i == _hoveredCard;
            float spread = _hoveredCard >= 0 && i < _hoveredCard ? -CardSpread() : _hoveredCard >= 0 && i > _hoveredCard ? CardSpread() : 0f;
            var card = _cards[i];
            var position = new Vector2(CardBaseX(i) + spread, CardBaseY(i) + (hovered ? HoverCardLift() : _selected.Contains(i) ? SelectedCardLift() : 0f));
            var scale = hovered ? new Vector2(HoverCardScale(), HoverCardScale()) : Vector2.One;
            float rotation = hovered ? 0 : CardBaseRotation(i);
            card.ZIndex = hovered ? 10 : _selected.Contains(i) ? 2 : 0;
            if (tween != null)
            {
                tween.TweenProperty(card, "position", position, .16f);
                tween.TweenProperty(card, "scale", scale, .16f);
                tween.TweenProperty(card, "rotation", rotation, .16f);
            }
            else
            {
                card.Position = position;
                card.Scale = scale;
                card.Rotation = rotation;
            }
        }
    }

    Button MakeCard(string key, int index)
    {
        var sym = _engine!.Rules.Symbols[key];
        var description = SymbolDescription(key, sym);
        int cardWidth = (int)CardWidth();
        int cardHeight = (int)CardHeight();
        // Keep the button itself fixed-size and render the two text blocks in
        // labels. Button.Text does not wrap reliably when a card is scaled,
        // so a long effect used to widen the whole hand.
        var b = Button("", SymbolColor(key), cardWidth, cardHeight);
        b.AddThemeFontSizeOverride("font_size", cardWidth <= 60 ? 9 : cardWidth < 100 ? 11 : 14);
        b.TooltipText = $"{sym.Name}\n{description}";
        b.PivotOffset = new Vector2(cardWidth * .5f, cardHeight * .5f);
        var art = new CardDecoration { Accent = SymbolColor(key), MouseFilter = MouseFilterEnum.Ignore };
        Full(art); b.AddChild(art); b.MoveChild(art, 0);
        var content = new VBoxContainer { Name = "CardText", MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        content.ClipContents = true;
        content.CustomMinimumSize = Vector2.Zero;
        content.SizeFlagsHorizontal = SizeFlags.Fill;
        content.SetAnchorsPreset(LayoutPreset.FullRect);
        content.OffsetLeft = 8f; content.OffsetTop = 10f; content.OffsetRight = -8f; content.OffsetBottom = -10f;
        content.AddThemeConstantOverride("separation", cardWidth < 80 ? 1 : 4);
        var nameLabel = Text(sym.Name, cardWidth <= 60 ? 9 : cardWidth < 100 ? 11 : 17, Colors.White);
        nameLabel.Name = "CardName"; nameLabel.MouseFilter = MouseFilterEnum.Ignore;
        nameLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart; nameLabel.ClipText = true;
        nameLabel.SizeFlagsHorizontal = SizeFlags.Fill;
        nameLabel.CustomMinimumSize = new Vector2(Math.Max(1, cardWidth - 16), cardWidth < 80 ? 14 : 24);
        var descriptionLabel = Text(description, cardWidth < 100 ? 8 : 11, new Color(.97f, .94f, 1f));
        descriptionLabel.Name = "CardDescription"; descriptionLabel.MouseFilter = MouseFilterEnum.Ignore;
        descriptionLabel.AutowrapMode = TextServer.AutowrapMode.Arbitrary; descriptionLabel.ClipText = true;
        descriptionLabel.SizeFlagsHorizontal = SizeFlags.Fill;
        descriptionLabel.CustomMinimumSize = new Vector2(Math.Max(1, cardWidth - 16), cardWidth < 80 ? 0 : Math.Max(24f, cardHeight * .34f));
        descriptionLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        if (cardWidth < 80) descriptionLabel.Visible = false;
        content.AddChild(nameLabel); content.AddChild(descriptionLabel); b.AddChild(content);
        b.MouseEntered += () => HoverCard(index, true); b.MouseExited += () => HoverCard(index, false); b.Pressed += () => ToggleCard(index); return b;
    }

    void HoverCard(int index, bool on)
    {
        if (index < 0 || index >= _cards.Count) return;
        if (on) _hoveredCard = index;
        else if (_hoveredCard == index) _hoveredCard = -1;
        UpdateCardLayout(true);
        if (!on && _building) UpdateHint();
    }

    float CardBaseX(int index)
    {
        if (_engine == null) return 0;
        int count = _engine.CurrentPlayer.Hand.Count;
        float available = _handLayer?.Size.X ?? 1010f;
        float cardWidth = CardWidth();
        const float hoverInset = 12f;
        float usable = Math.Max(0f, available - hoverInset * 2f);
        float preferredGap = SixPlayerLayout()
            ? (count <= 8 ? 58f : 52f)
            : CompactCards() ? (count <= 8 ? 60f : 48f) : count <= 8 ? 108f : 82f;
        float maxGap = count <= 1 ? 0f : Math.Max(0f, (usable - cardWidth) / (count - 1));
        float gap = count <= 1 ? 0f : Math.Min(preferredGap, maxGap);
        float start = hoverInset + (count <= 1 ? Math.Max(0f, (usable - cardWidth) * .5f) : Math.Max(0f, (usable - cardWidth - gap * (count - 1)) * .5f));
        return start + gap * index;
    }

    bool SixPlayerLayout() => _engine?.Players.Count > 3;
    bool CompactSixViewport() => SixPlayerLayout() && Size.Y < 560f;
    bool CompactCards() => Size.Y < 470f || Size.X < 620f || SixPlayerLayout();
    float CardWidth() => Size.Y < 470f
        ? 56f
        : SixPlayerLayout()
            ? Math.Clamp(Size.X * .092f, 104f, 118f)
            : Size.X < 620f ? Math.Clamp(Size.X * .17f, 56f, 104f) : 132f;
    float CardHeight() => Size.Y < 470f ? 40f : CardWidth() * (SixPlayerLayout() ? 1.28f : 1.32f);
    float SelectedCardLift() => Size.Y < 470f ? -6f : CompactCards() ? -8f : -26f;
    float HoverCardLift() => Size.Y < 470f ? -16f : SixPlayerLayout() ? -48f : Size.X < 620f || CompactSixViewport() ? -42f : -76f;
    float HoverCardScale() => SixPlayerLayout() ? 1.22f : CompactCards() ? 1.18f : 1.3f;
    float CardSpread() => CompactCards() ? 6f : 12f;

    float CardBaseY(int index)
    {
        if (_engine == null) return 0;
        int count = _engine.CurrentPlayer.Hand.Count;
        float center = (count - 1) / 2f;
        float fanHeight = Size.Y < 470f ? .5f : CompactCards() ? 1.2f : 1.5f;
        return Mathf.Abs(index - center) * fanHeight;
    }

    float CardBaseRotation(int index)
    {
        if (_engine == null) return 0;
        int count = _engine.CurrentPlayer.Hand.Count;
        float center = (count - 1) / 2f;
        return (index - center) * (Size.Y < 470f ? .006f : .018f);
    }

    void ToggleCard(int index)
    {
        if (!_building || _engine == null) return;
        if (!_selected.Add(index)) _selected.Remove(index);
        UpdateCardHighlights();
        UpdateCardLayout(true);
        UpdateHint();
    }

    void UpdateHint()
    {
        if (_engine == null || _hint == null) return;
        var hand = _engine.CurrentPlayer.Hand;
        var selected = _selected.Select(i => hand[i]).ToList();
        var options = _engine.GetPlayOptions(_engine.CurrentPlayer);
        bool exact = options.Any(o => Same(o.Cards, selected));
        var next = hand
            .Select((key, index) => (key, index))
            .Where(x => !_selected.Contains(x.index))
            .Where(x => options.Any(o => ContainsCards(o.Cards, selected.Append(x.key))))
            .Select(x => _engine.Rules.Symbols[x.key].Name)
            .Distinct()
            .ToList();
        string continuation = next.Count == 0 ? "没有可继续接入的象征" : $"可接入：{string.Join("、", next)}";
        _hint.Text = selected.Count == 0
            ? "构筑阶段 · 先选必要象征；金色边框表示可接牌。"
            : exact
                ? $"方程式成立 · 可确认构筑；{continuation}"
                : next.Count > 0
                    ? $"构筑中 · {continuation}"
                    : "当前组合无法组成魔法，请取消一张象征。";
    }

    static bool Same(IEnumerable<string> a, IEnumerable<string> b) => a.OrderBy(x => x).SequenceEqual(b.OrderBy(x => x));

    static bool ContainsCards(IEnumerable<string> source, IEnumerable<string> wanted)
    {
        var counts = source.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        foreach (var key in wanted.GroupBy(x => x))
            if (!counts.TryGetValue(key.Key, out var n) || n < key.Count()) return false;
        return true;
    }

    // Keep the actual vertical space once the viewport is tall enough for the
    // full layout; only very short windows use the conservative design band.
    static float LayoutBandHeight(Vector2 viewport)
        => viewport.Y >= 520f
            ? viewport.Y
            : Math.Min(viewport.Y, Math.Max(480f, viewport.X * .68f));

    void ToggleBuild()
    {
        if (_engine == null || !_engine.CurrentPlayer.IsHuman) return; _building = true; _selected.Clear(); _construct!.Text = "确认构筑"; _pass!.Text = "取消构筑"; _pass!.Disabled = false; _hint!.Text = "构筑阶段：点击卡牌选择象征，再次点击取消。";
        if (_buildDim != null) _buildDim.Visible = true;
        RenderHand();
        UpdateCardLayout(true);
        _construct!.Pressed -= ToggleBuild; _construct!.Pressed += ConfirmBuild;
    }

    void ConfirmBuild()
    {
        var selected = _selected.Select(i => _engine!.CurrentPlayer.Hand[i]).ToList();
        var play = _engine!.GetPlayOptions(_engine.CurrentPlayer).FirstOrDefault(o => Same(o.Cards, selected));
        if (play == null)
        {
            Toast("您选择的象征无法构成一个魔法", new Color(1f, .35f, .4f));
            CancelBuild();
            return;
        }
        if (_buildDim != null) _buildDim.Visible = false; _building = false; _pending = play; _construct!.Text = "构筑魔法"; _pass!.Text = "Pass"; _pass!.Disabled = false; _construct!.Pressed -= ConfirmBuild; _construct!.Pressed += ToggleBuild; ShowTarget(play);
    }

    void Pass()
    {
        if (_engine == null || _aiBusy || !_engine.CurrentPlayer.IsHuman) return;
        if (_building) { CancelBuild(); return; }
        _selected.Clear(); _engine.Pass(); Refresh(); AdvanceAiAsync();
    }

    void CancelBuild()
    {
        if (_engine == null || !_building) return;
        _building = false;
        _selected.Clear();
        _construct!.Text = "构筑魔法";
        _construct!.Pressed -= ConfirmBuild;
        _construct!.Pressed += ToggleBuild;
        _pass!.Text = "Pass";
        _pass!.Disabled = false;
        _hint!.Text = "悬停查看象征，点击构筑后选择卡牌。";
        if (_buildDim != null) _buildDim.Visible = false;
        Refresh();
        UpdateCardLayout(true);
    }

    void ShowTarget(PlayOption play)
    {
        if (_engine == null) return; CloseOverlay(); _targeting = true; if (_handLayer != null) _handLayer.Visible = false; if (_hint != null) _hint.Visible = false; if (_construct != null) _construct.Visible = false; if (_pass != null) _pass.Visible = false;
        var o = new Control(); Full(o); _overlay = o; AddChild(o);
        var shade = new ColorRect { Color = new Color(.02f, .01f, .05f, .55f), MouseFilter = MouseFilterEnum.Ignore }; Full(shade); o.AddChild(shade);
        var p = Panel(new Color(.17f, .1f, .3f, .98f), new Color(.72f, .46f, 1f));
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        var targetPlayers = _engine.Players.Where(q => !_extraTarget ? (play.Mode == "heal" || play.Mode == "buff" || q != _engine.CurrentPlayer) : (q != _engine.CurrentPlayer && q != _firstTarget)).ToList();
        float threePlayerGap = _engine.Players.Count == 3
            ? Math.Abs(ActorPosition(2, 3, viewport).X - ActorPosition(1, 3, viewport).X) - 186f
            : float.MaxValue;
        bool compactTargets = viewport.Y < 560f
            || (_engine.Players.Count == 3 ? threePlayerGap < 280f : viewport.X < 1100f);
        const float compactTargetGap = 8f;
        const float compactTargetMinWidth = 80f;
        int targetColumns = compactTargets
            ? Math.Max(1, Math.Min(targetPlayers.Count,
                (int)Math.Max(1f, (viewport.X - 24f + compactTargetGap) / (compactTargetMinWidth + compactTargetGap))))
            : 0;
        int targetRows = compactTargets && targetPlayers.Count > 0 ? (int)Math.Ceiling(targetPlayers.Count / (double)targetColumns) : 0;
        float targetStripHeight = compactTargets ? targetRows * 66f + 12f : 0f;
        float panelWidth = _engine.Players.Count == 3 && !compactTargets
            ? Math.Clamp(Math.Min(460f, threePlayerGap), 280f, 460f)
            : Math.Clamp(viewport.X - 32f, 280f, 460f);
        float panelHeight = Math.Clamp(viewport.Y * .42f, 280f, 340f);
        if (compactTargets) panelHeight = Math.Clamp(viewport.Y - targetStripHeight - 44f, 84f, 320f);
        p.CustomMinimumSize = new Vector2(panelWidth, panelHeight);
        p.Size = new Vector2(panelWidth, panelHeight);
        p.Position = new Vector2((viewport.X - panelWidth) * .5f,
            compactTargets ? 8f : (_engine.Players.Count == 3 ? 110f : 195f));
        _targetPanel = p;
        var effectSummary = string.Join(" · ", play.Cards.Select(c => SymbolDescription(c, _engine.Rules.Symbols[c])).Distinct());
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; v.AddThemeConstantOverride("separation", 8); v.AddChild(Text(_extraTarget ? "选择第二目标" : "选择施法目标", 24, Gold));
        var detailText = Text($"{play.SchoolName}\n强度 {play.Power}\n{play.Description}\n效果：{effectSummary}", 15);
        float detailHeight = compactTargets ? 86 : panelWidth < 350 ? 148 : 112;
        detailText.CustomMinimumSize = new Vector2(Math.Max(220f, panelWidth - 40f), detailHeight);
        detailText.Size = new Vector2(Math.Max(220f, panelWidth - 40f), detailHeight);
        detailText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(detailText);
        if (!_simple && _engine.CurrentPlayer.Character != null && _engine.CurrentPlayer.UltAvailable)
        {
            int ultimateWidth = (int)Math.Clamp(panelWidth - 52f, 220f, 300f);
            var ultimate = Button(_useUltimate ? "已启用必杀 · 强度 ×2" : "使用必杀 · 强度 ×2", _useUltimate ? new Color(.58f, .3f, .2f) : new Color(.35f, .2f, .52f), ultimateWidth, 38);
            ultimate.ToggleMode = true;
            ultimate.ButtonPressed = _useUltimate;
            ultimate.Toggled += pressed =>
            {
                _useUltimate = pressed;
                ultimate.Text = pressed ? "已启用必杀 · 强度 ×2" : "使用必杀 · 强度 ×2";
                var tone = pressed ? new Color(.58f, .3f, .2f) : new Color(.35f, .2f, .52f);
                var edge = pressed ? Gold : new Color(1, 1, 1, .18f);
                ultimate.AddThemeStyleboxOverride("normal", Style(tone, 12, 1, edge));
                ultimate.AddThemeStyleboxOverride("hover", Style(tone.Lightened(.12f), 12, 1, edge));
                ultimate.AddThemeStyleboxOverride("pressed", Style(tone.Darkened(.12f), 12, 1, Gold));
            };
            v.AddChild(ultimate);
        }
        if ((play.Mode == "heal" || play.Mode == "buff") && !_extraTarget)
        {
            int selfWidth = (int)Math.Clamp(panelWidth - 80f, 150f, 190f);
            var self = Button("对自己发动", Violet, selfWidth, 40);
            self.Pressed += () => PickTarget(_engine.CurrentPlayer);
            v.AddChild(self);
        }
        var cancel = Button("取消", new Color(.3f, .16f, .28f), 120, 34); cancel.Pressed += CancelTargetSelection; v.AddChild(cancel);
        if (compactTargets || panelHeight < 320f)
        {
            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(panelWidth - 16f, panelHeight - 16f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            v.CustomMinimumSize = new Vector2(Math.Max(220f, panelWidth - 24f), 0);
            scroll.AddChild(v);
            p.AddChild(scroll);
        }
        else
        {
            p.AddChild(v);
        }
        o.AddChild(p);
        for (int targetIndex = 0; targetIndex < targetPlayers.Count; targetIndex++)
        {
            var target = targetPlayers[targetIndex];
            var actor = Button($"{target.Name}\nHP {target.Hp}/{target.MaxHp}", target == _engine.CurrentPlayer ? new Color(.38f, .22f, .62f, .94f) : new Color(.22f, .27f, .52f, .94f), 150, 58);
            if (compactTargets)
            {
                int column = targetIndex % targetColumns;
                int rowIndex = targetIndex / targetColumns;
                float gap = compactTargetGap;
                float buttonWidth = Math.Clamp((viewport.X - 24f - gap * (targetColumns - 1)) / targetColumns, 64f, 150f);
                float rowWidth = buttonWidth * targetColumns + gap * (targetColumns - 1);
                actor.Size = new Vector2(buttonWidth, 58f);
                actor.CustomMinimumSize = new Vector2(buttonWidth, 58f);
                actor.Position = new Vector2((viewport.X - rowWidth) * .5f + column * (buttonWidth + gap), viewport.Y - targetStripHeight + rowIndex * 66f);
            }
            else
            {
                actor.Position = ActorPosition(target.Idx, _engine.Players.Count, Size) - new Vector2(75, 29);
            }
            actor.Pressed += () => PickTarget(target); o.AddChild(actor);
        }
    }

    async void PickTarget(PlayerState target)
    {
        if (_engine == null || _pending == null || _attackBusy) return;
        if (!_extraTarget && _pending.HasBind) { _firstTarget = target; _extraTarget = true; ShowTarget(_pending); return; }
        bool useUltimate = _useUltimate;
        var caster = _engine.CurrentPlayer;
        var primary = _extraTarget ? _firstTarget : target;
        var extra = _extraTarget ? target : null;
        _targeting = false;
        CloseOverlay();
        Refresh();
        await PlayAttackAnimation(caster, primary, extra);
        if (_engine == null || _pending == null) return;
        _engine.Cast(caster, _pending, primary, extra, useUltimate);
        SpellFeedback(_pending, caster, primary, useUltimate, extra); _selected.Clear(); _pending = null; _firstTarget = null; _extraTarget = false; _useUltimate = false; Refresh(); AdvanceAiAsync();
    }

    async Task PlayAttackAnimation(PlayerState caster, PlayerState? target, PlayerState? extraTarget)
    {
        if (_engine == null || target == null || _attackBusy) return;
        _attackBusy = true;
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        var art = new AttackTelegraphArt(ActorPosition(caster.Idx, _engine.Players.Count, viewport), ActorPosition(target.Idx, _engine.Players.Count, viewport), extraTarget == null ? new Color(1f, .4f, .28f) : new Color(1f, .68f, .28f));
        Full(art); AddChild(art);
        if (_turn != null) _turn.Text = $"{caster.Name} 瞄准 {target.Name}…";
        var aim = CreateTween(); aim.TweenMethod(Callable.From<float>(art.SetProgress), 0f, .34f, .32f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        await ToSignal(aim, Tween.SignalName.Finished);
        if (_engine == null || !GodotObject.IsInstanceValid(art)) { _attackBusy = false; return; }
        await ToSignal(GetTree().CreateTimer(.18), SceneTreeTimer.SignalName.Timeout);
        var release = CreateTween(); release.TweenMethod(Callable.From<float>(art.SetProgress), .34f, 1f, .52f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        await ToSignal(release, Tween.SignalName.Finished);
        if (GodotObject.IsInstanceValid(art))
        {
            art.Released = true;
            art.QueueRedraw();
            await ToSignal(GetTree().CreateTimer(.18), SceneTreeTimer.SignalName.Timeout);
            if (GodotObject.IsInstanceValid(art)) art.QueueFree();
        }
        _attackBusy = false;
    }

    void CloseOverlay()
    {
        _overlay?.QueueFree();
        _overlay = null;
        _targetPanel = null;
        _settingsPanel = null;
        _gameOverPanel = null;
    }

    void CancelTargetSelection()
    {
        _pending = null; _firstTarget = null; _extraTarget = false; _useUltimate = false; _targeting = false; _selected.Clear(); CloseOverlay(); Refresh();
        UpdateCardLayout(true);
    }

    void SpellFeedback(PlayOption play, PlayerState? caster, PlayerState? target, bool usedUltimate = false, PlayerState? extraTarget = null)
    {
        if (_engine == null) return;
        var flash = new ColorRect { Color = new Color(.8f, .68f, 1f, .22f), MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        Full(flash); AddChild(flash);
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        float feedbackWidth = Math.Clamp(viewport.X - 32f, 280f, 460f);
        var impacts = _engine.LastCastImpacts.ToList();
        int damageTotal = impacts.Where(i => !i.IsHealing).Sum(i => i.Amount);
        int healingTotal = impacts.Where(i => i.IsHealing).Sum(i => i.Amount);
        bool effectiveUltimate = _engine.LastCastUsedUltimate;
        bool selfBuff = play.Mode == "buff" && (target == null || target == caster);
        float feedbackHeight = viewport.Y < 500f ? 112f : 96f;
        if (damageTotal > 0 && healingTotal > 0) feedbackHeight += 20f;
        float feedbackX = (viewport.X - feedbackWidth) * .5f;
        // Keep the textual summary in the top information band. The table
        // remains visually clear so the attack arrow and hit reaction are the
        // primary feedback instead of a center-screen dialog.
        float feedbackY = Math.Clamp(viewport.Y * .11f, 86f, Math.Max(86f, viewport.Y - feedbackHeight - 24f));
        var feedback = Panel(new Color(.11f, .06f, .22f, .96f), Gold);
        feedback.CustomMinimumSize = new Vector2(feedbackWidth, feedbackHeight);
        feedback.Size = new Vector2(feedbackWidth, feedbackHeight);
        feedback.Position = new Vector2(feedbackX, feedbackY);
        feedback.PivotOffset = new Vector2(feedbackWidth * .5f, feedbackHeight * .5f);
        feedback.Scale = new Vector2(.82f, .82f);
        feedback.Modulate = new Color(1, 1, 1, 0);
        var feedbackBox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        feedbackBox.AddThemeConstantOverride("separation", 2);
        var intensity = effectiveUltimate ? play.Power * 2 : play.Power;
        var targetText = target == null ? "" : $" → {target.Name}{(extraTarget == null ? "" : $" + {extraTarget.Name}")}";
        var title = Text($"{play.SchoolName}{targetText}", viewport.X < 520f ? 20 : 24, Gold);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        title.CustomMinimumSize = new Vector2(feedbackWidth - 24f, 34f);
        title.Size = new Vector2(feedbackWidth - 24f, 34f);
        feedbackBox.AddChild(title);
        feedbackBox.AddChild(Text($"强度 {intensity}{(effectiveUltimate ? "  ·  必杀 ×2" : "")}", 16, new Color(.9f, .86f, 1f)));
        if (damageTotal > 0)
            feedbackBox.AddChild(Text($"实际结算伤害 {damageTotal}", 15, new Color(1f, .52f, .58f)));
        if (healingTotal > 0)
            feedbackBox.AddChild(Text($"实际回复 {healingTotal}", 15, new Color(.52f, 1f, .72f)));
        if (selfBuff)
            feedbackBox.AddChild(Text("增幅：永久基础伤害 +1，并抽 1 张牌", 14, Gold));
        var impactTargets = new List<(Vector2 Position, Color Color)>();
        foreach (var group in impacts.GroupBy(i => i.Target.Idx))
        {
            var impact = group.First();
            int damage = group.Where(i => !i.IsHealing).Sum(i => i.Amount);
            int healing = group.Where(i => i.IsHealing).Sum(i => i.Amount);
            if (damage > 0)
            {
                _board?.TriggerHit(impact.Target.Idx);
                if (impact.Target.IsHuman)
                    PlayerDamageFlash();
                AddImpactVisual(impact.Target, -damage, new Color(1f, .36f, .46f), impactTargets);
            }
            if (healing > 0)
                AddImpactVisual(impact.Target, healing, new Color(.45f, 1f, .72f), impactTargets);
        }
        if (selfBuff && caster != null && !impacts.Any(i => i.Target == caster))
            AddImpactVisual(caster, 0, Gold, impactTargets, "增幅");
        if (impactTargets.Count > 0)
        {
            var impactArt = new ImpactArt(impactTargets);
            Full(impactArt);
            AddChild(impactArt);
            var impactTween = TrackFeedbackTween(CreateTween());
            impactTween.TweenProperty(impactArt, "modulate:a", 0f, .62f).SetDelay(.08f);
            impactTween.TweenCallback(Callable.From(() =>
            {
                impactArt.QueueFree();
                ReleaseFeedbackTween(impactTween);
            }));
        }
        foreach (var knocked in _engine.LastCastKnockouts)
            ShowKnockoutAnimation(knocked);
        feedback.AddChild(feedbackBox); AddChild(feedback);
        var t = TrackFeedbackTween(CreateTween()); t.SetParallel();
        t.TweenProperty(flash, "modulate:a", .65f, .08f);
        t.TweenProperty(feedback, "modulate:a", 1f, .12f);
        t.TweenProperty(feedback, "scale", Vector2.One, .24f).SetTrans(Tween.TransitionType.Back);
        t.TweenProperty(feedback, "position:y", Math.Max(64f, feedbackY - Math.Min(14f, viewport.Y * .025f)), .42f).SetTrans(Tween.TransitionType.Quad);
        t.TweenProperty(feedback, "modulate:a", 0f, .62f).SetDelay(.72f);
        t.TweenProperty(flash, "modulate:a", 0f, .42f).SetDelay(.35f);
        t.Chain().TweenCallback(Callable.From(() =>
        {
            flash.QueueFree();
            feedback.QueueFree();
            ReleaseFeedbackTween(t);
        }));
    }

    Tween TrackFeedbackTween(Tween tween)
    {
        _feedbackTweens.Add(tween);
        return tween;
    }

    void ReleaseFeedbackTween(Tween tween) => _feedbackTweens.Remove(tween);

    void AddImpactVisual(PlayerState? target, int amount, Color color,
        List<(Vector2 Position, Color Color)> impactTargets, string? customText = null)
    {
        if (target == null || _engine == null) return;
        impactTargets.Add((ActorPosition(target.Idx, _engine.Players.Count, Size), color));
        FloatingImpact(target, amount, color, customText);
    }

    void FloatingImpact(PlayerState target, int amount, Color color, string? customText = null)
    {
        if (_engine == null) return;
        string value = customText ?? (amount > 0 ? $"+{amount}" : $"{amount}");
        var label = Text(value, 28, color);
        label.Position = ActorPosition(target.Idx, _engine.Players.Count, Size) + new Vector2(-42, -66);
        label.Size = new Vector2(84, 42);
        label.PivotOffset = new Vector2(42, 21);
        label.ZIndex = 30;
        AddChild(label);
        var tween = TrackFeedbackTween(CreateTween());
        tween.SetParallel();
        tween.TweenProperty(label, "position:y", label.Position.Y - 52f, .62f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "scale", new Vector2(1.12f, 1.12f), .16f).SetTrans(Tween.TransitionType.Back);
        tween.TweenProperty(label, "modulate:a", 0f, .3f).SetDelay(.28f);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            label.QueueFree();
            ReleaseFeedbackTween(tween);
        }));
    }

    void PlayerDamageFlash()
    {
        var edge = new ColorRect { Color = new Color(1f, .06f, .12f, 0f), MouseFilter = MouseFilterEnum.Ignore };
        Full(edge); AddChild(edge);
        var tween = TrackFeedbackTween(CreateTween());
        tween.TweenProperty(edge, "color:a", .34f, .1f);
        tween.TweenProperty(edge, "color:a", 0f, .16f);
        tween.TweenProperty(edge, "color:a", .24f, .09f);
        tween.TweenProperty(edge, "color:a", 0f, .28f);
        if (_healthPanel != null)
        {
            var origin = _healthPanel.Position;
            tween.Parallel().TweenProperty(_healthPanel, "position:x", origin.X + 8f, .08f);
            tween.Chain().TweenProperty(_healthPanel, "position:x", origin.X - 7f, .08f);
            tween.Chain().TweenProperty(_healthPanel, "position:x", origin.X, .12f);
        }
        tween.Chain().TweenCallback(Callable.From(() => { edge.QueueFree(); ReleaseFeedbackTween(tween); }));
    }

    void ShowKnockoutAnimation(PlayerState target)
    {
        if (_engine == null) return;
        var art = new KnockoutArt(ActorPosition(target.Idx, _engine.Players.Count, Size), CharacterColorFor(target));
        Full(art); AddChild(art);
        var tween = TrackFeedbackTween(CreateTween());
        tween.TweenMethod(Callable.From<float>(art.SetProgress), 0f, 1f, 1.25f).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenCallback(Callable.From(() => { art.QueueFree(); ReleaseFeedbackTween(tween); }));
    }

    static Color CharacterColorFor(PlayerState p) => p.Character?.Key switch
    {
        "pyromancer" => new Color(.72f, .22f, .3f),
        "rock" => new Color(.3f, .42f, .5f),
        "quill" => new Color(.25f, .56f, .72f),
        "amplifier" => new Color(.58f, .3f, .78f),
        "healer" => new Color(.28f, .64f, .48f),
        "recycler" => new Color(.62f, .42f, .22f),
        _ => new Color(.34f, .25f, .5f),
    };

    void Toast(string message, Color color)
    {
        CloseOverlay(); var o = new Control(); Full(o); _overlay = o; AddChild(o); var p = Panel(new Color(.2f, .06f, .14f, .98f), color); p.CustomMinimumSize = new Vector2(500, 84); p.AddChild(Text(message, 21, color)); var c = new CenterContainer(); Full(c); c.AddChild(p); o.AddChild(c);
        var t = CreateTween(); t.TweenInterval(.9); t.TweenCallback(Callable.From(() => { if (_overlay == o) CloseOverlay(); }));
    }

    async void AdvanceAiAsync()
    {
        var engine = _engine;
        if (engine == null || _aiBusy) return;
        _aiBusy = true;
        bool processedAi = false;
        bool activeTurn = false;
        int actorIndex = -1;
        try
        {
            while (ReferenceEquals(_engine, engine) && !engine.GameOver && !engine.CurrentPlayer.IsHuman)
            {
                processedAi = true;
                if (!activeTurn || actorIndex != engine.CurrentPlayerIndex)
                {
                    actorIndex = engine.CurrentPlayerIndex;
                    var info = engine.StartCurrentTurn(); Refresh(); _turn!.Text = $"{engine.CurrentPlayer.Name} 正在抽牌…";
                    await ToSignal(GetTree().CreateTimer(_fastAi ? .18 : .32), SceneTreeTimer.SignalName.Timeout);
                    if (!ReferenceEquals(_engine, engine)) return;
                    if (info.ForcedPass)
                    {
                        _turn!.Text = $"{engine.CurrentPlayer.Name} 被迫 Pass…";
                        await ToSignal(GetTree().CreateTimer(_fastAi ? .22 : .4), SceneTreeTimer.SignalName.Timeout);
                        engine.Pass(); activeTurn = false; Refresh(); continue;
                    }
                    activeTurn = true;
                }
                _turn!.Text = $"{engine.CurrentPlayer.Name} 正在挑选流派…";
                await ToSignal(GetTree().CreateTimer(_fastAi ? .2 : .35), SceneTreeTimer.SignalName.Timeout);
                if (!ReferenceEquals(_engine, engine)) return;
                _turn!.Text = $"{engine.CurrentPlayer.Name} 正在构筑魔法…";
                var play = AiPlayer.ChoosePlay(engine, engine.CurrentPlayer);
                if (play == null)
                {
                    await ToSignal(GetTree().CreateTimer(_fastAi ? .22 : .4), SceneTreeTimer.SignalName.Timeout);
                    engine.Pass(); Refresh(); continue;
                }
                _turn!.Text = $"{engine.CurrentPlayer.Name} 组合象征：{play.SchoolName}";
                await ToSignal(GetTree().CreateTimer(_fastAi ? .3 : .5), SceneTreeTimer.SignalName.Timeout);
                if (!ReferenceEquals(_engine, engine)) return;
                var target = AiPlayer.ChooseTarget(engine, engine.CurrentPlayer, play); var extra = play.HasBind ? AiPlayer.ChooseExtraTarget(engine, engine.CurrentPlayer, play, target!) : null;
                _turn!.Text = target == null ? $"{engine.CurrentPlayer.Name} 准备施法…" : $"{engine.CurrentPlayer.Name} 锁定目标：{target.Name}";
                bool useUltimate = AiPlayer.WantsUltimate(engine, engine.CurrentPlayer, play);
                var caster = engine.CurrentPlayer;
                await PlayAttackAnimation(caster, target, extra);
                if (!ReferenceEquals(_engine, engine)) return;
                engine.Cast(caster, play, target, extra, useUltimate); SpellFeedback(play, caster, target, useUltimate, extra); Refresh();
                await ToSignal(GetTree().CreateTimer(_fastAi ? .4 : .7), SceneTreeTimer.SignalName.Timeout);
                if (!ReferenceEquals(_engine, engine)) return;
                if (engine.CurrentPlayerIndex != actorIndex) activeTurn = false;
            }
        }
        finally
        {
            if (ReferenceEquals(_engine, engine))
            {
                _aiBusy = false;
                if (engine.GameOver) ShowGameOver(); else if (processedAi) Refresh(true); else Refresh();
            }
        }
    }

    void ShowGameOver()
    {
        if (_engine == null) return; CloseOverlay(); var o = new Control(); Full(o); _overlay = o; AddChild(o); var shade = new ColorRect { Color = new Color(.02f, .01f, .08f, .84f) }; Full(shade); o.AddChild(shade);
        var viewport = Size.X > 0 ? Size : new Vector2(1280, 860);
        int playerCount = _engine.Players.Count;
        float panelWidth = Math.Clamp(viewport.X - 24f, 320f, 660f);
        float panelHeight = Math.Clamp(viewport.Y - 24f, 300f, 620f);
        float innerWidth = Math.Max(260f, panelWidth - 40f);
        int rowHeight = (int)Math.Clamp((panelHeight - 260f) / Math.Max(1, playerCount), 32f, 48f);
        var p = Panel(new Color(.13f, .08f, .25f, .98f), Gold);
        p.CustomMinimumSize = new Vector2(panelWidth, panelHeight);
        p.Size = new Vector2(panelWidth, panelHeight);
        _gameOverPanel = p;
        var v = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", playerCount >= 6 ? 4 : 8);
        v.AddChild(Text("魔法回响", 34, Gold)); v.AddChild(Text("对局结束 · 最终结算", 16, new Color(.86f, .82f, .96f)));
        var ranking = _engine.Players.OrderByDescending(q => q.Score).ThenByDescending(q => q.KoDealt).ThenByDescending(q => q.Hp).ToList();
        var winner = ranking[0];
        var winnerBar = Panel(new Color(.34f, .22f, .12f, .82f), new Color(1f, .82f, .34f, .78f)); winnerBar.CustomMinimumSize = new Vector2(innerWidth, 54); winnerBar.Size = new Vector2(innerWidth, 54);
        var winnerText = Text($"冠军  ·  {winner.Name}   {winner.Score} 分", viewport.X < 520f ? 18 : 22, Gold); winnerText.VerticalAlignment = VerticalAlignment.Center; winnerBar.AddChild(winnerText); v.AddChild(winnerBar);
        v.AddChild(Text("排名                         得分        伤害 / 击破 / 被击破", 12, new Color(.72f, .68f, .84f)));
        for (int i = 0; i < ranking.Count; i++)
        {
            var player = ranking[i];
            var row = Panel(i == 0 ? new Color(.28f, .19f, .12f, .9f) : new Color(.1f, .07f, .2f, .88f), i == 0 ? Gold : new Color(.4f, .3f, .58f, .65f));
            row.CustomMinimumSize = new Vector2(innerWidth, rowHeight); row.Size = new Vector2(innerWidth, rowHeight);
            var line = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; line.AddThemeConstantOverride("separation", 8);
            int rankWidth = innerWidth < 420 ? 34 : 42;
            int scoreWidth = (int)Math.Clamp(innerWidth * .2f, 62f, 88f);
            int statsWidth = (int)Math.Clamp(innerWidth * .32f, 88f, 150f);
            var rank = Text(i == 0 ? "冠" : $"{i + 1}", rowHeight < 40 ? 16 : 20, i == 0 ? Gold : new Color(.82f, .78f, .94f)); rank.CustomMinimumSize = new Vector2(rankWidth, rowHeight); line.AddChild(rank);
            var name = Text(player.Name, 16, i == 0 ? Gold : Colors.White); name.HorizontalAlignment = HorizontalAlignment.Left; name.SizeFlagsHorizontal = SizeFlags.ExpandFill; line.AddChild(name);
            var score = Text($"{player.Score} 分", rowHeight < 40 ? 13 : 16, i == 0 ? Gold : new Color(.92f, .88f, 1f)); score.CustomMinimumSize = new Vector2(scoreWidth, rowHeight); line.AddChild(score);
            var stats = Text($"{player.DamageDealt} / {player.KoDealt} / {player.KoTaken}", rowHeight < 40 ? 10 : 13, new Color(.78f, .74f, .9f)); stats.CustomMinimumSize = new Vector2(statsWidth, rowHeight); line.AddChild(stats);
            row.AddChild(line); v.AddChild(row);
        }
        var actions = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center }; actions.AddThemeConstantOverride("h_separation", 14); actions.AddThemeConstantOverride("v_separation", 8);
        int actionWidth = innerWidth < 500 ? (int)Math.Clamp((innerWidth - 14f) * .5f, 130f, 250f) : 250;
        var again = Button("再来一局", Violet, actionWidth); again.Pressed += () => StartGame(_simple); actions.AddChild(again);
        var menu = Button("返回主菜单", new Color(.22f, .16f, .35f), innerWidth < 500 ? actionWidth : 220); menu.Pressed += BuildMenu; actions.AddChild(menu); v.AddChild(actions);
        if (panelHeight < 500f)
        {
            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(panelWidth - 16f, panelHeight - 16f),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            v.CustomMinimumSize = new Vector2(Math.Max(280f, innerWidth), 0);
            scroll.AddChild(v);
            p.AddChild(scroll);
        }
        else
        {
            p.AddChild(v);
        }
        var c = new CenterContainer(); Full(c); c.AddChild(p); o.AddChild(c);
        p.PivotOffset = new Vector2(panelWidth * .5f, panelHeight * .5f); p.Scale = new Vector2(.82f, .82f); p.Modulate = new Color(1, 1, 1, 0); var intro = CreateTween(); intro.SetParallel(); intro.TweenProperty(p, "scale", Vector2.One, .35f).SetTrans(Tween.TransitionType.Back); intro.TweenProperty(p, "modulate:a", 1f, .28f);
    }

    static string EffectText(SymbolDef sym) => sym.Wildcard ? "万能：可替代 1 个必要象征" : sym.Effects.Count == 0 ? "基础色牌：不附加效果" : string.Join("\n", sym.Effects.Select(e => e.Type switch
    {
        EffectType.Splash => "溅射：目标相邻角色各受 1 点伤害",
        EffectType.NoDraw => $"少抽：目标下回合少抽 {e.N} 张",
        EffectType.DiscardRandom => $"弃牌：目标随机弃 {e.N} 张",
        EffectType.NoMagic => $"封法：目标 {e.Turns} 回合不能施法",
        EffectType.ForcedPass => $"强制 Pass：目标 {e.Turns} 回合只能 Pass",
        EffectType.SelfDraw => $"抽牌：自己额外抽 {e.N} 张",
        EffectType.ExtraCast => "再施法：本回合获得一次额外施法",
        EffectType.Capacity => $"容量：自己手牌上限 +{e.Self}，目标 {(e.Target < 0 ? "-1" : $"+{e.Target}")}，持续 {e.Turns} 回合",
        EffectType.Erosion => $"侵蚀：目标受到本次强度 {e.Frac:P0} 的持续伤害",
        EffectType.Weight => "重量：目标下回合造成的伤害降低 50%",
        EffectType.Bind => "束缚：需要选择第二个目标，二者共享伤害",
        EffectType.Opposition => "对立：与目标永久对立，之后互相伤害 +2",
        EffectType.Steal => "偷取：从目标手牌随机拿 1 张",
        EffectType.FetchDiscard => "回收：从弃牌堆随机拿 1 张",
        EffectType.AllDiscard => $"全场弃牌：所有角色随机弃 {e.N} 张",
        EffectType.Multiply => "倍率：最终强度 ×1.3",
        _ => "特殊效果"
    }));

    static string SymbolDescription(string key, SymbolDef sym)
    {
        string detail = key switch
        {
            "red" => "基础象征：火焰流派", "blue" => "基础象征：冻结流派", "green" => "基础象征：环境流派", "white" => "基础象征：治愈流派", "black" => "基础象征：破坏流派",
            "transmute" => "万能替代：可替代 1 个必要象征", "path" => "基础构筑：连接空间流派", "impact" => "邻位溅射：相邻角色各受 1 点伤害",
            "purify" => "目标弃牌：随机弃 1 张手牌", "vessel" => "容量变化：自己 +1、目标 -1，持续 3 回合",
            "weight" => "目标减伤：下回合造成的伤害降低 50%", "erode" => "持续侵蚀：按本次强度造成持续伤害", "chaos" => "目标少抽：下回合少抽 1 张牌",
            "bind" => "连接第二目标：两名目标共享伤害", "oppose" => "永久对立：双方互相伤害 +2", "oscillate" => "禁止施法：目标下回合不能施法",
            "fixedpt" => "强制 Pass：目标下回合只能 Pass", "void" => "弃 2 张牌，并在下回合不抽牌", "micro" => "回收弃牌：随机拿回 1 张",
            "macro" => "全场弃牌：所有角色随机弃 1 张", "weave" => "偷取手牌：从目标随机拿 1 张", "star" => "额外抽牌：自己抽 4 张",
            "lightspeed" => "抽 2 张，并获得一次额外施法", "singularity" => "强度倍率：最终强度 ×1.3", _ => EffectText(sym)
        };
        if (sym.Units > 1)
            detail += $"（计 {sym.Units} 个单位）";
        return detail;
    }

    sealed partial class CardDecoration : Control
    {
        public Color Accent = new Color(.5f, .3f, .8f);

        public override void _Draw()
        {
            var s = Size;
            if (s.X <= 4f || s.Y <= 4f)
                return;
            float inset = Math.Min(9f, s.X * .08f);
            float stripe = Math.Clamp(s.Y * .035f, 2f, 5f);
            DrawRect(new Rect2(inset, inset, Math.Max(2f, s.X - inset * 2f), stripe), new Color(Accent.Lightened(.28f), .72f));
            DrawRect(new Rect2(inset, Math.Max(inset + stripe, s.Y - inset - stripe), Math.Max(2f, s.X - inset * 2f), stripe), new Color(Accent.Darkened(.18f), .8f));
            var center = new Vector2(s.X * .5f, Math.Min(s.Y * .32f, 42f));
            float radius = Math.Clamp(s.X * .11f, 4f, 10f);
            DrawCircle(center, radius, new Color(Accent.Lightened(.35f), .18f));
            DrawArc(center, radius, 0f, Mathf.Tau, 16, new Color(Accent.Lightened(.42f), .62f), 1.2f);
            DrawLine(new Vector2(inset, s.Y * .58f), new Vector2(s.X - inset, s.Y * .58f), new Color(1f, 1f, 1f, .1f), 1f);
        }
    }

    static Color SymbolColor(string key) => key switch
    {
        "red" => new Color(.65f, .18f, .25f), "blue" => new Color(.14f, .3f, .68f), "green" => new Color(.15f, .48f, .32f), "white" => new Color(.55f, .56f, .74f), "black" => new Color(.11f, .1f, .2f), "transmute" => new Color(.42f, .18f, .64f), "path" => new Color(.55f, .36f, .16f), "impact" => new Color(.72f, .29f, .12f), "purify" => new Color(.15f, .52f, .58f), "vessel" => new Color(.18f, .4f, .64f), "weight" => new Color(.32f, .35f, .45f), "erode" => new Color(.27f, .42f, .24f), "chaos" => new Color(.66f, .16f, .62f), "bind" => new Color(.65f, .39f, .18f), "oppose" => new Color(.63f, .18f, .19f), _ => new Color(.25f, .26f, .4f)
    };

    sealed partial class ImpactArt : Control
    {
        readonly List<(Vector2 Position, Color Color)> _targets;
        double _phase;

        public ImpactArt(IEnumerable<(Vector2 Position, Color Color)> targets)
        {
            _targets = targets.ToList();
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Process(double delta)
        {
            _phase += delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            float pulse = (float)(_phase / .62f);
            foreach (var target in _targets)
            {
                float radius = 30f + Math.Min(28f, pulse * 42f);
                float alpha = Math.Max(0f, .42f - pulse * .34f);
                DrawCircle(target.Position, radius, new Color(target.Color, alpha * .28f));
                DrawArc(target.Position, radius, 0, Mathf.Tau, 40, new Color(target.Color, alpha), 3f);
                DrawArc(target.Position, radius * .68f, (float)_phase * 4f, (float)_phase * 4f + 4.2f, 24, new Color(target.Color, alpha + .12f), 2f);
            }
        }
    }

    sealed partial class AttackTelegraphArt : Control
    {
        readonly Vector2 _from;
        readonly Vector2 _to;
        readonly Color _color;
        float _progress;
        public bool Released;
        public float Progress { get => _progress; set { _progress = value; QueueRedraw(); } }

        public AttackTelegraphArt(Vector2 from, Vector2 to, Color color)
        {
            _from = from; _to = to; _color = color; MouseFilter = MouseFilterEnum.Ignore;
        }

        public void SetProgress(float value)
        {
            _progress = value;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var end = _from.Lerp(_to, Mathf.Clamp(_progress, 0f, 1f));
            var direction = (_to - _from).Normalized();
            var side = new Vector2(-direction.Y, direction.X);
            float alpha = Released ? .92f : .62f;
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f;
                float b = Math.Min(a + .035f, Mathf.Clamp(_progress, 0f, 1f));
                if (b <= a) break;
                DrawLine(_from.Lerp(_to, a), _from.Lerp(_to, b), new Color(_color, alpha), Released ? 5f : 3f);
            }
            if (_progress > .02f)
            {
                float head = Released ? 22f : 16f;
                DrawPolygon(new[] { end, end - direction * head + side * (head * .46f), end - direction * head - side * (head * .46f) }, new[] { new Color(_color, .96f) });
                DrawCircle(end, Released ? 9f : 6f, new Color(_color, .24f));
            }
        }
    }

    sealed partial class KnockoutArt : Control
    {
        readonly Vector2 _center;
        readonly Color _color;
        float _progress;
        public float Progress { get => _progress; set { _progress = value; QueueRedraw(); } }

        public KnockoutArt(Vector2 center, Color color)
        {
            _center = center; _color = color; MouseFilter = MouseFilterEnum.Ignore;
        }

        public void SetProgress(float value)
        {
            _progress = value;
            QueueRedraw();
        }

        public override void _Draw()
        {
            float p = Mathf.Clamp(_progress, 0f, 1f);
            float alpha = 1f - p;
            DrawCircle(_center, 34f + p * 34f, new Color(_color, .12f * alpha));
            DrawArc(_center, 30f + p * 38f, 0f, Mathf.Tau, 42, new Color(Gold, .9f * alpha), 3f);
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.Tau * i / 10f;
                var start = _center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (18f + p * 12f);
                var end = start + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (18f + p * 34f);
                DrawLine(start, end, new Color(new Color(.72f, .74f, .82f), .8f * alpha), 2f);
            }
            if (p > .65f)
                DrawString(ThemeDB.FallbackFont, _center + new Vector2(-42, 58), "重构中…", HorizontalAlignment.Center, 84, 13, new Color(Gold, alpha));
        }
    }

    sealed partial class ModeArt : Control
    {
        double _phase;
        public override void _Process(double delta) { _phase += delta; QueueRedraw(); }
        public override void _Draw()
        {
            var s = Size;
            float p = .5f + .5f * Mathf.Sin((float)_phase * 1.3f);
            var center = new Vector2(s.X * .5f, s.Y * .45f);
            DrawCircle(center, Math.Min(s.X, s.Y) * .42f, new Color(.1f, .05f, .2f, .22f));
            for (int i = 0; i < 5; i++)
                DrawArc(center, 130f + i * 42f + p * 6f, -1.9f + i * .12f, 1.7f + i * .1f, 80, new Color(.55f, .3f, .9f, .18f + p * .05f), 2f);
            for (int i = 0; i < 16; i++)
            {
                float a = Mathf.Tau * i / 16f + (float)_phase * .05f;
                var point = center + new Vector2(Mathf.Cos(a) * (210f + (i % 3) * 36f), Mathf.Sin(a) * (150f + (i % 2) * 28f));
                DrawCircle(point, 2f + (i % 3), new Color(1f, .82f, .34f, .22f + p * .18f));
            }
            DrawLine(new Vector2(0, s.Y * .78f), new Vector2(s.X, s.Y * .78f), new Color(.72f, .48f, 1f, .1f), 2f);
        }
    }

    static Vector2 PlayerAnchorPosition(Vector2 viewport)
    {
        if (viewport == default) viewport = new Vector2(1280, 860);
        bool ultraCompact = viewport.Y < 470f;
        float handY = ResolvedHandY(viewport.X, viewport.Y);
        float y = ultraCompact
            ? Math.Max(100f, handY + 26f)
            : Math.Min(viewport.Y - 58f, handY + 178f);
        return new Vector2(viewport.X * .5f, y);
    }

    static Vector2 ActorPosition(int index, int count, Vector2 viewport = default)
    {
        if (viewport == default) viewport = new Vector2(1280, 860);
        if (index == 0)
            return PlayerAnchorPosition(viewport);

        bool compact = viewport.Y < 560f;
        if (count == 3)
        {
            float y = compact ? 104f : 142f;
            float inset = Math.Clamp(viewport.X * .17f, 96f, 220f);
            return index == 1
                ? new Vector2(inset, y)
                : new Vector2(viewport.X - inset, y);
        }

        // Five opponents are arranged like a mahjong table: three seats in
        // the upper rail and one seat on each side. They are deliberately
        // outside the felt; BoardArt draws them first so the tabletop can
        // occlude the inner edge of the side seats.
        float topY = compact ? 86f : 138f;
        float sideY = compact ? Math.Max(170f, viewport.Y * .31f) : viewport.Y * .28f;
        return index switch
        {
            1 => new Vector2(viewport.X * .20f, topY),
            2 => new Vector2(viewport.X * .50f, topY),
            3 => new Vector2(viewport.X * .80f, topY),
            4 => new Vector2(Math.Clamp(viewport.X * .115f, 108f, 154f), sideY),
            _ => new Vector2(viewport.X - Math.Clamp(viewport.X * .115f, 108f, 154f), sideY),
        };
    }

    static float TableRadius(Vector2 viewport)
    {
        if (viewport.Y < 470f)
            return Math.Clamp(viewport.Y * .58f, 190f, 260f);
        if (viewport.Y < 560f)
            return Math.Clamp(viewport.Y * .52f, 230f, 330f);
        return Math.Clamp(viewport.Y * .48f, 300f, 420f);
    }

    static float TableCenterY(Vector2 viewport)
    {
        if (viewport.Y < 470f)
            return viewport.Y * .47f;
        if (viewport.Y < 560f)
            return viewport.Y * .55f;
        // The table is intentionally weighted toward the lower middle of the
        // screen, like a seated tabletop view. Use the rendered ellipse's
        // vertical extent for the clamp so it can grow without being forced
        // back to the exact screen center.
        float preferred = viewport.Y * .68f;
        float verticalRadius = TableRadius(viewport) * .56f;
        return Math.Min(preferred, viewport.Y - 16f - verticalRadius);
    }

    static float ResponsiveHandHeight(float height) => height < 470f
        ? Math.Clamp(height * .12f, 40f, 64f)
        : Math.Clamp(height * .18f, 150f, 150f);

    static float ResponsiveHandY(float height, float handHeight) => height < 470f
        ? Math.Max(92f, height - handHeight - 132f)
        : Math.Max(250f, height - 270f);

    // Resolve the final hand position after the responsive bottom stack has
    // been laid out. Board rendering and interaction overlays must use this
    // same value or they can overlap on narrow windows.
    static float ResolvedHandY(float width, float height)
    {
        float handHeight = ResponsiveHandHeight(height);
        float baseHandY = ResponsiveHandY(height, handHeight);
        bool ultraCompact = height < 470f;
        bool narrowStack = width < 620f;
        float horizontalMargin = Math.Clamp(width * .02f, 16f, 28f);
        float actionWidth = Math.Clamp(width * .34f, 300f, 390f);
        float actionX = Math.Max(horizontalMargin, (width - actionWidth) * .5f);
        float hudWidth = Math.Clamp(width * .31f, 270f, 390f);
        const float panelGap = 18f;
        bool wideEnoughForOriginalRow = !narrowStack
            && actionX + actionWidth + panelGap + hudWidth <= width - horizontalMargin;
        bool compactBottom = !wideEnoughForOriginalRow;
        if (!compactBottom)
            return baseHandY;

        float actionHeight = ultraCompact ? 40f : 56f;
        float healthHeight = ultraCompact ? 32f : 48f;
        float actionY = ultraCompact
            ? height - actionHeight - healthHeight - 8f
            : Math.Max(baseHandY + handHeight + 8f, height - 112f);
        return Math.Max(92f, actionY - handHeight - (ultraCompact ? 12f : 60f));
    }

    static List<(string Text, Color Color)> StatusBadges(PlayerState p)
    {
        var badges = new List<(string, Color)>();
        if (p.Erosion.Count > 0) badges.Add(($"侵蚀 {p.Erosion.Sum()}", new Color(1f, .45f, .36f)));
        if (p.NoMagicThisTurn || p.NoMagicTurns > 0) badges.Add(($"封法 {Math.Max(1, p.NoMagicTurns)}", new Color(.7f, .42f, 1f)));
        if (p.ForcedPassThisTurn || p.ForcedPassTurns > 0) badges.Add(($"Pass {Math.Max(1, p.ForcedPassTurns)}", new Color(.45f, .72f, 1f)));
        if (p.NoDrawNext > 0) badges.Add(($"少抽 {p.NoDrawNext}", new Color(.37f, .72f, .95f)));
        if (p.AtkPenalty > 0) badges.Add(($"减伤 {(int)(p.AtkPenalty * 100)}%", new Color(.9f, .7f, .3f)));
        if (p.AtkBonus > 0) badges.Add(($"增伤 +{p.AtkBonus * 25}%", new Color(1f, .58f, .31f)));
        if (p.PermFlat > 0) badges.Add(($"共鳴 +{p.PermFlat}", new Color(.53f, .88f, .67f)));
        if (p.CapacityTurns > 0 && p.CapacityMod != 0)
            badges.Add(($"手牌上限 {(p.CapacityMod > 0 ? "+" : "")}{p.CapacityMod}", new Color(.48f, .76f, .88f)));
        if (p.VulnTurns > 0) badges.Add(($"易傷 +{p.VulnBonus}", new Color(1f, .38f, .48f)));
        if (p.LinkTurns > 0 && p.LinkPartner >= 0) badges.Add(("连接", new Color(.92f, .48f, .82f)));
        if (p.Opposed.Count > 0) badges.Add(($"对立 {p.Opposed.Count}", new Color(.86f, .36f, .3f)));
        return badges;
    }

    sealed partial class MenuArt : Control
    {
        double _pulsePhase;

        public override void _Process(double delta)
        {
            _pulsePhase += delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var s = Size;
            float pulse = .5f + .5f * Mathf.Sin((float)_pulsePhase * 1.8f);
            DrawRect(new Rect2(Vector2.Zero, s), new Color(.035f, .025f, .09f));
            DrawRect(new Rect2(0, 0, s.X * .52f, s.Y), new Color(.08f, .035f, .16f, .34f));
            var focus = new Vector2(s.X * .23f, s.Y * .5f);
            for (int ring = 0; ring < 5; ring++)
                DrawArc(focus, 118 + ring * 24, -Mathf.Pi * .82f, Mathf.Pi * .78f, 64,
                    new Color(.48f, .27f, .82f, .12f + pulse * .06f - ring * .018f), 2);
            for (int i = 0; i < 12; i++)
            {
                var star = new Vector2(70 + i * 97, 90 + (i % 4) * 115);
                float sparkle = .32f + .2f * Mathf.Sin((float)_pulsePhase * 2.4f + i * .8f);
                DrawCircle(star, 2 + i % 3 + sparkle, new Color(.76f, .6f, 1f, sparkle));
                if (i > 0)
                    DrawLine(star, new Vector2(70 + (i - 1) * 97, 90 + ((i - 1) % 4) * 115), new Color(.45f, .28f, .72f, .1f), 1);
            }
            DrawCircle(focus, 210 + pulse * 8f, new Color(.16f, .08f, .3f, .58f + pulse * .08f));
            DrawArc(focus, 188, 0, Mathf.Tau, 96, new Color(.42f, .24f, .68f, .22f), 2);
            DrawArc(focus, 170 + pulse * 3f, 0, Mathf.Tau, 80, new Color(.7f, .42f, 1f, .4f + pulse * .12f), 3);
            DrawArc(focus, 142, -.4f + pulse * .18f, 2.1f + pulse * .18f, 48, new Color(1f, .82f, .34f, .28f + pulse * .1f), 2);
            var hero = new Vector2(s.X * .23f, s.Y * .5f + 12);
            DrawCircle(hero + new Vector2(0, -44), 92 + pulse * 4f, new Color(.42f, .22f, .7f, .11f + pulse * .06f));
            DrawCircle(hero + new Vector2(0, -100), 38, new Color(.82f, .58f, .9f, .95f));
            DrawPolygon(new[] { hero + new Vector2(-74, 115), hero + new Vector2(-42, -36), hero + new Vector2(0, -12), hero + new Vector2(42, -36), hero + new Vector2(74, 115) }, new[] { new Color(.17f, .1f, .31f, .98f) });
            DrawLine(hero + new Vector2(-55, 12), hero + new Vector2(-120, -40), new Color(.8f, .56f, 1f, .85f), 5);
            DrawCircle(hero + new Vector2(-120, -40), 9, new Color(1f, .82f, .34f, .9f));
            DrawArc(hero + new Vector2(0, -52), 58, .25f, 2.9f, 32, new Color(.82f, .58f, .96f, .5f), 2);
        }
    }

    sealed partial class BoardArt : Control
    {
        public GameEngine? Engine;
        double _pulsePhase;
        readonly Dictionary<int, float> _hitPulses = new();

        public void TriggerHit(int index) => _hitPulses[index] = 0f;

        public override void _Process(double delta)
        {
            _pulsePhase += delta;
            foreach (var key in _hitPulses.Keys.ToList())
            {
                _hitPulses[key] += (float)delta;
                if (_hitPulses[key] > 1.35f) _hitPulses.Remove(key);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            var s = Size;
            DrawRect(new Rect2(Vector2.Zero, s), new Color(.035f, .025f, .09f));
            DrawRect(new Rect2(0, 0, s.X, 90), new Color(.06f, .04f, .14f, .9f));
            bool ultraCompact = s.Y < 470f;
            bool compactSix = Engine?.Players.Count > 3 && s.Y < 560f;
            if (Engine != null)
            {
                // Opponent widgets live below the tabletop layer. This keeps
                // the play surface readable and lets the table naturally mask
                // the inner edge of side seats when art assets are added.
                foreach (var player in Engine.Players)
                    if (!player.IsHuman)
                        DrawExternalPlayer(player, Pos(player.Idx, Engine.Players.Count, s, Vector2.Zero), s, compactSix);
            }
            float tableRadius = TableRadius(s);
            var center = new Vector2(s.X * .5f, TableCenterY(s));
            var tableScale = compactSix ? new Vector2(1.38f, .62f) : ultraCompact ? new Vector2(1.08f, .48f) : new Vector2(1.62f, .78f);
            DrawSetTransform(center, 0, tableScale);
            DrawCircle(Vector2.Zero, tableRadius, new Color(.12f, .2f, .22f));
            DrawCircle(Vector2.Zero, tableRadius - 20f, new Color(.08f, .13f, .17f, .72f));
            DrawArc(Vector2.Zero, tableRadius, 0, Mathf.Tau, 96, new Color(.55f, .36f, .18f), compactSix || ultraCompact ? 10 : 16);
            DrawArc(Vector2.Zero, tableRadius - 19f, 0, Mathf.Tau, 96, new Color(.76f, .54f, .28f, .4f), 3);
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Tau * i / 12f;
                DrawLine(new Vector2(Mathf.Cos(a) * (tableRadius - 98f), Mathf.Sin(a) * (tableRadius - 98f)), new Vector2(Mathf.Cos(a) * (tableRadius - 38f), Mathf.Sin(a) * (tableRadius - 38f)), new Color(.72f, .54f, .3f, .18f), 2);
            }
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            float pulse = .5f + .5f * Mathf.Sin((float)_pulsePhase * 3f);
            DrawCircle(center, 98 + pulse * 5f, new Color(.1f, .06f, .22f, .32f));
            DrawArc(center, 92 + pulse * 4f, 0, Mathf.Tau, 48, new Color(.68f, .42f, .92f, .34f + pulse * .2f), 2 + pulse);
            DrawArc(center, 62, -.8f, 1.25f, 32, new Color(1f, .82f, .34f, .3f), 2);
            DrawPolygon(new[] { center + new Vector2(0, -24), center + new Vector2(24, 0), center + new Vector2(0, 24), center + new Vector2(-24, 0) }, new[] { new Color(.38f, .2f, .58f, .38f) });
            if (Engine == null) return;
        }

        void DrawExternalPlayer(PlayerState p, Vector2 pos, Vector2 size, bool compact)
        {
            bool current = p.Idx == Engine?.CurrentPlayerIndex;
            float cardWidth = compact ? Math.Clamp(size.X * .19f, 152f, 196f) : Math.Clamp(size.X * .18f, 198f, 232f);
            float cardHeight = compact ? 72f : 96f;
            var rect = new Rect2(pos.X - cardWidth * .5f, pos.Y - cardHeight * .5f, cardWidth, cardHeight);
            var tokenColor = CharacterColor(p, current);
            var hitPhase = _hitPulses.TryGetValue(p.Idx, out var hitTime) ? hitTime : -1f;
            if (hitPhase >= 0f)
                rect.Position += new Vector2(Mathf.Sin(hitPhase * 42f) * Mathf.Max(0f, 1f - hitPhase) * 5f, 0f);
            DrawRect(rect, new Color(.045f, .025f, .11f, .94f));
            DrawRect(new Rect2(rect.Position, new Vector2(rect.Size.X, 2f)), current ? Gold : new Color(tokenColor, .72f));
            DrawRect(new Rect2(rect.Position + new Vector2(0, rect.Size.Y - 2f), new Vector2(rect.Size.X, 2f)), new Color(tokenColor, .42f));
            var tokenCenter = rect.Position + new Vector2(compact ? 28f : 34f, rect.Size.Y * .42f);
            float tokenRadius = compact ? 16f : 23f;
            DrawCircle(tokenCenter, tokenRadius, tokenColor);
            DrawArc(tokenCenter, tokenRadius + (current ? 4f + Mathf.Sin((float)_pulsePhase * 3f) * 1.5f : 3f), 0, Mathf.Tau, 40,
                current ? Gold : new Color(.9f, .3f, .42f, .78f), current ? 3f : 2f);
            if (hitPhase >= 0f)
            {
                float hitAlpha = Mathf.Max(0f, .8f - hitPhase * .55f);
                DrawArc(tokenCenter, tokenRadius + 8f + hitPhase * 16f, 0f, Mathf.Tau, 32, new Color(1f, .28f, .32f, hitAlpha), 3f);
            }
            DrawString(ThemeDB.FallbackFont, tokenCenter + new Vector2(-12f, 5f), CharacterGlyph(p, p.Idx), HorizontalAlignment.Center, 24, compact ? 10 : 14, Colors.White);

            float textX = rect.Position.X + (compact ? 50f : 64f);
            float textWidth = Math.Max(50f, rect.Size.X - (textX - rect.Position.X) - 8f);
            DrawString(ThemeDB.FallbackFont, new Vector2(textX, rect.Position.Y + (compact ? 18f : 22f)), p.Name, HorizontalAlignment.Left, textWidth, compact ? 9 : 12, new Color(.95f, .92f, 1f));
            if (!compact && p.Character != null)
                DrawString(ThemeDB.FallbackFont, new Vector2(textX, rect.Position.Y + 38f), p.Character.Name, HorizontalAlignment.Left, textWidth, 9, new Color(.72f, .68f, .84f));

            float hpY = rect.Position.Y + (compact ? 30f : 48f);
            float hpWidth = Math.Max(54f, rect.Size.X - (textX - rect.Position.X) - 8f);
            float hp = Math.Clamp((float)p.Hp / Math.Max(1, p.MaxHp), 0f, 1f);
            DrawRect(new Rect2(textX, hpY, hpWidth, compact ? 5f : 7f), new Color(.05f, .03f, .1f));
            DrawRect(new Rect2(textX, hpY, hpWidth * hp, compact ? 5f : 7f), new Color(.9f, .25f, .45f));
            DrawString(ThemeDB.FallbackFont, new Vector2(textX, hpY + (compact ? 14f : 16f)), $"{p.Hp}/{p.MaxHp}  ·  手牌 {p.Hand.Count}", HorizontalAlignment.Left, hpWidth, compact ? 8 : 9, new Color(.84f, .8f, .94f));

            int shownCards = Math.Min(compact ? 4 : 5, p.Hand.Count);
            float cardY = rect.Position.Y + rect.Size.Y - (compact ? 13f : 17f);
            float cardGap = compact ? 9f : 11f;
            for (int c = 0; c < shownCards; c++)
            {
                bool thinking = p.Idx == Engine?.CurrentPlayerIndex;
                float lift = thinking ? -3f - Mathf.Sin((float)_pulsePhase * 3.2f + c * .72f) * 2f : 0f;
                var cardRect = new Rect2(textX + c * cardGap, cardY + lift, compact ? 6f : 7f, compact ? 9f : 11f);
                DrawRect(cardRect, new Color(.12f, .34f, .72f, .9f));
                DrawLine(cardRect.Position + new Vector2(1f, 2f), cardRect.Position + new Vector2(cardRect.Size.X - 1f, 2f), new Color(.58f, .78f, 1f, .5f), 1f);
            }
            var badges = StatusBadges(p);
            if (badges.Count > 0)
                DrawString(ThemeDB.FallbackFont, new Vector2(textX + shownCards * cardGap + 4f, cardY + (compact ? 8f : 10f)), badges[0].Text, HorizontalAlignment.Left, Math.Max(20f, rect.End.X - textX - shownCards * cardGap - 6f), compact ? 7 : 8, badges[0].Color);
        }

        static Color CharacterColor(PlayerState p, bool current)
        {
            Color baseColor = p.Character?.Key switch
            {
                "pyromancer" => new Color(.72f, .22f, .3f, .96f),
                "rock" => new Color(.3f, .42f, .5f, .96f),
                "quill" => new Color(.25f, .56f, .72f, .96f),
                "amplifier" => new Color(.58f, .3f, .78f, .96f),
                "healer" => new Color(.28f, .64f, .48f, .96f),
                "recycler" => new Color(.62f, .42f, .22f, .96f),
                _ => new Color(.24f, .17f, .38f, .96f),
            };
            return current ? baseColor.Lightened(.14f) : baseColor;
        }

        static string CharacterGlyph(PlayerState p, int index)
        {
            if (p.Character != null && !string.IsNullOrEmpty(p.Character.Name))
                return p.Character.Name.Substring(0, 1);
            return p.IsHuman ? "你" : $"AI{index}";
        }

        void DrawStatusBadge(Vector2 pos, PlayerState p, bool compactSix)
        {
            var badges = StatusBadges(p);
            if (compactSix || Size.Y < 470f)
            {
                if (badges.Count == 0)
                    return;
                var b = badges[0];
                if (compactSix)
                {
                    float badgeX = pos.X + 20f;
                    if (badgeX + 24f > Size.X - 4f)
                        badgeX = pos.X - 44f;
                    badgeX = Math.Clamp(badgeX, 4f, Math.Max(4f, Size.X - 28f));
                    float badgeY = Size.X < 420f && p.Idx > 0 && p.Idx % 2 == 1
                        ? pos.Y + 8f
                        : pos.Y - 6f;
                    var badgeRect = new Rect2(badgeX, badgeY, 24f, 12f);
                    DrawRect(badgeRect, new Color(.07f, .035f, .14f, .94f));
                    DrawRect(new Rect2(badgeRect.Position, new Vector2(2f, badgeRect.Size.Y)), b.Color);
                    int separator = b.Text.IndexOf(' ');
                    string value = separator >= 0 ? b.Text[(separator + 1)..] : "";
                    if (badges.Count > 1)
                        value += $"+{badges.Count - 1}";
                    DrawString(ThemeDB.FallbackFont, badgeRect.Position + new Vector2(3f, 9f),
                        $"{BadgeGlyph(b.Text)}{value}", HorizontalAlignment.Left, 25, 6, new Color(.94f, .91f, 1f));
                    return;
                }
                float compactWidth = 58f;
                float compactX = Math.Clamp(pos.X - compactWidth * .5f, 4f, Math.Max(4f, Size.X - compactWidth - 4f));
                float y = Math.Clamp(pos.Y - 48f, 64f, Math.Max(64f, Size.Y - 18f));
                var rect = new Rect2(compactX, y, compactWidth, 16f);
                DrawRect(rect, new Color(.07f, .035f, .14f, .94f));
                DrawRect(new Rect2(rect.Position, new Vector2(3, rect.Size.Y)), b.Color);
                DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(8, 12), BadgeGlyph(b.Text), HorizontalAlignment.Left, 10, 9, b.Color);
                DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(21, 12), b.Text, HorizontalAlignment.Left, 35, 8, new Color(.94f, .91f, 1f));
                return;
            }
            int shown = Math.Min(4, badges.Count);
            bool openLeft = pos.X > Size.X * .62f;
            float width = 122f;
            float leftStats = Math.Clamp(pos.X - 132f, 8f, Math.Max(8f, Size.X - 124f));
            float x = openLeft ? pos.X - width - 58f : pos.X + 58f;
            bool sideFits = openLeft
                ? x + width <= leftStats - 8f
                : x + width <= Size.X - 8f;
            if (!sideFits)
            {
                x = Math.Clamp(pos.X - width * .5f, 8f, Math.Max(8f, Size.X - width - 8f));
                openLeft = false;
            }
            float startY = sideFits
                ? pos.Y - 42f
                : Math.Max(86f, pos.Y - 82f - shown * 22f);
            for (int i = 0; i < shown; i++)
            {
                var b = badges[i];
                var rect = new Rect2(x, startY + i * 22, width, 19);
                DrawRect(rect, new Color(.07f, .035f, .14f, .94f));
                DrawRect(new Rect2(rect.Position, new Vector2(3, rect.Size.Y)), b.Color);
                var iconCenter = rect.Position + new Vector2(14, rect.Size.Y * .5f);
                DrawCircle(iconCenter, 7, new Color(b.Color, .22f));
                DrawArc(iconCenter, 7, 0, Mathf.Tau, 16, b.Color, 1.2f);
                DrawString(ThemeDB.FallbackFont, iconCenter + new Vector2(-4, 4), BadgeGlyph(b.Text), HorizontalAlignment.Center, 8, 9, b.Color);
                DrawString(ThemeDB.FallbackFont, rect.Position + new Vector2(27, 14), b.Text, HorizontalAlignment.Left, 90, 10, new Color(.94f, .91f, 1f));
            }
            if (badges.Count > shown)
            {
                DrawString(ThemeDB.FallbackFont, new Vector2(x, startY + shown * 22 + 14), $"+{badges.Count - shown} 状态", HorizontalAlignment.Left, 122, 10, new Color(.82f, .78f, .94f));
            }
        }

        static string BadgeGlyph(string text)
        {
            if (text.StartsWith("侵蚀", StringComparison.Ordinal)) return "E";
            if (text.StartsWith("封法", StringComparison.Ordinal)) return "X";
            if (text.StartsWith("Pass", StringComparison.Ordinal)) return "P";
            if (text.StartsWith("少抽", StringComparison.Ordinal)) return "D";
            if (text.StartsWith("减伤", StringComparison.Ordinal)) return "-";
            if (text.StartsWith("增伤", StringComparison.Ordinal)) return "+";
            if (text.StartsWith("共鳴", StringComparison.Ordinal)) return "R";
            if (text.StartsWith("手牌", StringComparison.Ordinal)) return "H";
            if (text.StartsWith("易傷", StringComparison.Ordinal)) return "V";
            if (text.StartsWith("连接", StringComparison.Ordinal)) return "L";
            if (text.StartsWith("对立", StringComparison.Ordinal)) return "O";
            return "!";
        }
        static Vector2 Pos(int i, int n, Vector2 size, Vector2 center)
        {
            return Main.ActorPosition(i, n, size);
        }
    }
}
