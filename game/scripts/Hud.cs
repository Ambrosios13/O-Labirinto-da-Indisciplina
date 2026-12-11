using Godot;
using Labirinto.Maze;

namespace Labirinto;

/// <summary>Textos, tela de transição e mapa de depuração em vista superior.</summary>
public partial class Hud : CanvasLayer
{
    private const int CellPixels = 8;
    private Label _info = null!;
    private ColorRect _fade = null!;
    private TextureRect _map = null!;
    private ColorRect _playerDot = null!;
    private Label _message = null!;
    private ShaderMaterial _screen = null!;
    private ColorRect _health = null!, _stamina = null!, _charge = null!;
    private const float BarWidth = 320, BossWidth = 700;
    private Control _boss = null!;
    private ColorRect _bossFill = null!;
    private Label _bossName = null!, _ending = null!;
    private PanelContainer _speech = null!;
    private Label _speechText = null!, _speechWho = null!;
    private StyleBoxFlat _speechBox = null!;

    public bool MapVisible
    {
        get => _map.Visible;
        set => _map.Visible = value;
    }

    public override void _Ready()
    {
        // O acabamento fica por baixo dos textos.
        _screen = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/screen.gdshader") };
        var filter = new ColorRect { Material = _screen, MouseFilter = Control.MouseFilterEnum.Ignore };
        filter.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(filter);

        _health = AddBar(new Color("c8323c"), 56, 18);
        _stamina = AddBar(new Color("7fbf4a"), 32, 10);
        _charge = new ColorRect { Color = new Color("ffd060"), MouseFilter = Control.MouseFilterEnum.Ignore };
        _charge.SetAnchorsPreset(Control.LayoutPreset.Center);
        AddChild(_charge);
        var crosshair = new ColorRect { Color = new Color(1, 1, 1, 0.65f), MouseFilter = Control.MouseFilterEnum.Ignore };
        crosshair.SetAnchorsPreset(Control.LayoutPreset.Center);
        (crosshair.OffsetLeft, crosshair.OffsetTop, crosshair.OffsetRight, crosshair.OffsetBottom) = (-2, -2, 2, 2);
        AddChild(crosshair);

        _boss = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _boss.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        AddChild(_boss);
        _boss.AddChild(new ColorRect { Color = new Color(0, 0, 0, 0.75f), Position = new Vector2(-BossWidth / 2 - 3, -57), Size = new Vector2(BossWidth + 6, 20) });
        _bossFill = new ColorRect { Color = new Color("d0463a"), Position = new Vector2(-BossWidth / 2, -54), Size = new Vector2(BossWidth, 14) };
        _boss.AddChild(_bossFill);
        _bossName = new Label { Position = new Vector2(-BossWidth / 2, -88), Size = new Vector2(BossWidth, 24), HorizontalAlignment = HorizontalAlignment.Center };
        _bossName.AddThemeFontSizeOverride("font_size", 22);
        _boss.AddChild(_bossName);

        // Caixa de fala do goblin, acima da barra do boss.
        _speech = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, GrowVertical = Control.GrowDirection.Begin };
        _speech.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        (_speech.OffsetLeft, _speech.OffsetRight, _speech.OffsetTop, _speech.OffsetBottom) = (-420, 420, -200, -135);
        var box = new StyleBoxFlat { BgColor = new Color(0.05f, 0.04f, 0.08f, 0.82f), BorderColor = new Color("62bda6") };
        box.SetCornerRadiusAll(10);
        box.BorderWidthLeft = 4;
        (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (20, 20, 10, 12);
        _speech.AddThemeStyleboxOverride("panel", box);
        _speechBox = box;
        var column = new VBoxContainer();
        var who = new Label { Text = "Goblin" };
        who.AddThemeFontSizeOverride("font_size", 17);
        who.AddThemeColorOverride("font_color", new Color("8ee0c8"));
        column.AddChild(who);
        _speechWho = who;
        _speechText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(790, 0) };
        _speechText.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(_speechText);
        _speech.AddChild(column);
        AddChild(_speech);

        _map = new TextureRect { Visible = false, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale };
        _map.SetAnchorsPreset(Control.LayoutPreset.Center);
        const int side = 760;
        _map.OffsetLeft = _map.OffsetTop = -side / 2;
        _map.OffsetRight = _map.OffsetBottom = side / 2;
        _map.OffsetTop += 45; // abaixo dos textos do canto
        _map.OffsetBottom += 45;
        _playerDot = new ColorRect { Color = new Color("ff3030"), Size = new Vector2(10, 10) };
        _map.AddChild(_playerDot);
        AddChild(_map);

        _fade = new ColorRect { Color = Colors.Black, Modulate = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_fade);

        _info = new Label { Position = new Vector2(16, 12) };
        _info.AddThemeColorOverride("font_color", new Color("b9b6c8"));
        AddChild(_info);

        _message = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        _message.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _message.OffsetBottom = -90;
        _message.MouseFilter = Control.MouseFilterEnum.Ignore;
        _message.AddThemeFontSizeOverride("font_size", 26);
        AddChild(_message);

        _flash = new ColorRect { Color = Colors.White, Modulate = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_flash);

        _ending = new Label { Visible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _ending.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _ending.AddThemeFontSizeOverride("font_size", 44);
        _ending.AddThemeColorOverride("font_color", new Color("ffe9a0"));
        AddChild(_ending);
    }

    private ColorRect AddBar(Color color, float fromBottom, float height)
    {
        ColorRect Make(Color fill, float grow)
        {
            var bar = new ColorRect { Color = fill, MouseFilter = Control.MouseFilterEnum.Ignore };
            bar.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
            (bar.OffsetLeft, bar.OffsetTop, bar.OffsetRight, bar.OffsetBottom) =
                (24 - grow, -fromBottom - grow, 24 + BarWidth + grow, -fromBottom + height + grow);
            AddChild(bar);
            return bar;
        }
        Make(new Color(0, 0, 0, 0.7f), 3);
        return Make(color, 0);
    }

    public void SetCombat(float health, float stamina, float charge, float damageFlash)
    {
        _health.OffsetRight = 24 + BarWidth * health;
        _stamina.OffsetRight = 24 + BarWidth * stamina;
        (_charge.OffsetLeft, _charge.OffsetRight, _charge.OffsetTop, _charge.OffsetBottom) = (-40 * charge, 40 * charge, 18, 22);
        _charge.Visible = charge > 0;
        _screen.SetShaderParameter("damage", damageFlash);
        _screen.SetShaderParameter("danger", health < 0.3f && health > 0 ? 0.3f : 0);
    }

    /// <summary>Barra do boss; null esconde.</summary>
    public void SetBoss(string? name, float health = 0)
    {
        _boss.Visible = name != null;
        if (name == null) return;
        _bossName.Text = name;
        _bossFill.Size = new Vector2(BossWidth * Mathf.Clamp(health, 0, 1), 14);
    }

    /// <summary>Fala do goblin; null esconde. A cor da caixa acompanha o tom.</summary>
    public void SetSpeech(string? text, Mood mood = Mood.Friendly)
    {
        _speech.Visible = text != null;
        // Só refaz o estilo quando a fala muda.
        if (text == null || (_speechText.Text == text && _speech.GetMeta("mood", -1).AsInt32() == (int)mood)) { PlaceSpeech(); return; }
        _speech.SetMeta("mood", (int)mood);
        var tone = new Color(mood switch
        {
            Mood.Wicked => "e0605a",
            Mood.Mystic => "b48cff",
            Mood.Song => "ffd070",
            Mood.Alert => "ff9a4a",
            _ => "62bda6",
        });
        _speechBox.BorderColor = tone;
        _speechWho.AddThemeColorOverride("font_color", tone.Lightened(0.3f));
        _speechWho.Text = mood == Mood.Song ? "Goblin (cantando)" : "Goblin";
        _speechText.Text = text;
        PlaceSpeech();
    }

    /// <summary>A caixa sobe quando a barra do boss está na tela.</summary>
    private void PlaceSpeech()
    {
        float bottom = _boss.Visible ? -100 : -40;
        if (_speech.OffsetBottom != bottom) (_speech.OffsetTop, _speech.OffsetBottom) = (bottom - 65, bottom);
    }

    public void ShowEnding(string text)
    {
        _ending.Text = text;
        _ending.Visible = true;
    }

    private ColorRect _flash = null!;

    /// <summary>Clarão rápido da tela (parry).</summary>
    public void Flash(Color color)
    {
        _flash.Color = color;
        _flash.Modulate = new Color(1, 1, 1, 0.45f);
        CreateTween().TweenProperty(_flash, "modulate:a", 0f, 0.3);
    }

    public void SetInfo(string text) => _info.Text = text;
    public void SetMessage(string text) => _message.Text = text;

    public Tween FadeTo(float alpha)
    {
        var tween = CreateTween();
        tween.TweenProperty(_fade, "modulate:a", alpha, 0.45);
        return tween;
    }

    public void SetLayout(MazeLayout layout)
    {
        var image = Image.CreateEmpty(layout.Width * CellPixels, layout.Height * CellPixels, false, Image.Format.Rgb8);
        image.Fill(new Color("101016"));
        var corridor = new Color("8d889c");
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int room = layout.RoomAt(x, y), mask = layout.MaskAt(x, y);
                var origin = new Vector2I(x * CellPixels, y * CellPixels);
                if (room >= 0)
                {
                    var color = layout.Rooms[room].Kind == RoomKind.Hub ? new Color("e0a040") : new Color("a03868");
                    image.FillRect(new Rect2I(origin, new Vector2I(CellPixels, CellPixels)), color);
                    continue;
                }
                image.FillRect(new Rect2I(origin + new Vector2I(2, 2), new Vector2I(4, 4)), corridor);
                if ((mask & Dir.N) != 0) image.FillRect(new Rect2I(origin + new Vector2I(2, 0), new Vector2I(4, 2)), corridor);
                if ((mask & Dir.S) != 0) image.FillRect(new Rect2I(origin + new Vector2I(2, 6), new Vector2I(4, 2)), corridor);
                if ((mask & Dir.W) != 0) image.FillRect(new Rect2I(origin + new Vector2I(0, 2), new Vector2I(2, 4)), corridor);
                if ((mask & Dir.E) != 0) image.FillRect(new Rect2I(origin + new Vector2I(6, 2), new Vector2I(2, 4)), corridor);
            }
        _map.Texture = ImageTexture.CreateFromImage(image);
    }

    public void SetPlayerPosition(Vector3 position, MazeConfig config)
    {
        var normalized = new Vector2(
            position.X / (config.Width * config.CellSize) + 0.5f,
            position.Z / (config.Height * config.CellSize) + 0.5f);
        _playerDot.Position = normalized * _map.Size - _playerDot.Size / 2;
    }
}
