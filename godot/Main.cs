using FlyingCopterClaim.Core;
using Godot;

namespace FlyingCopterClaim.Godot;

/// <summary>
/// Godot front-end for Flying Copter Claim, Level 1.
///
/// The game rules are NOT in this file. They live in the referenced
/// FlyingCopterClaim.Core project (Board / Game / Level / Enemy) — the
/// same Core the console version uses. This file only does three things:
///   1. Build a 3D board from the Game state (one thin box per tile,
///      taller gold boxes for walls, a teal copter, glossy balls,
///      spiky mines).
///   2. Turn key presses into Game.Step calls (one tile per press).
///   3. Turn a timer into Game.Tick calls (enemies move on a tick).
///
/// The board grid is still the flat 40x24 grid from the Core. Tile
/// (x, y) maps to world position (x - 19.5, 0, y - 11.5), so the board
/// is centred on the origin and the camera looks at it at an angle,
/// like the AirXonix reference screenshot.
///
/// No timer, no score — same as the console version. Target 60% to win.
/// </summary>
public partial class Main : Node3D
{
    private const float TickIntervalSeconds = 0.45f;

    private Game _game = null!;
    private MeshInstance3D[,] _tileNodes = null!;
    private Node3D _copterNode = null!;
    private Node3D _rotorNode = null!;
    private readonly List<Node3D> _enemyNodes = new();

    private Label _fillLabel = null!;
    private Label _livesLabel = null!;
    private Label _statusLabel = null!;

    private float _tickTimer;
    private float _time;

    // Shared meshes — one box/sphere reused by every tile/enemy.
    private static readonly BoxMesh TileMesh = new() { Size = new Vector3(0.96f, 0.12f, 0.96f) };
    private static readonly BoxMesh WallMesh = new() { Size = new Vector3(0.96f, 0.7f, 0.96f) };
    private static readonly BoxMesh BaseMesh = new() { Size = new Vector3(40.8f, 0.5f, 24.8f) };
    private static readonly SphereMesh CopterBodyMesh = new() { Radius = 0.42f, Height = 0.84f };
    private static readonly BoxMesh RotorMesh = new() { Size = new Vector3(1.4f, 0.04f, 0.14f) };
    private static readonly BoxMesh TailMesh = new() { Size = new Vector3(0.1f, 0.28f, 0.55f) };
    private static readonly SphereMesh BallMesh = new() { Radius = 0.38f, Height = 0.76f };
    private static readonly SphereMesh MineCoreMesh = new() { Radius = 0.34f, Height = 0.68f };
    private static readonly CylinderMesh SpikeMesh = new()
    {
        TopRadius = 0.0f,
        BottomRadius = 0.13f,
        Height = 0.4f,
    };

    // Shared materials — a tile changes state by swapping its material.
    private static readonly StandardMaterial3D EmptyMaterial = MakeMaterial(new Color(0.72f, 0.69f, 0.62f), roughness: 0.95f);
    private static readonly StandardMaterial3D ClaimedMaterial = MakeMaterial(new Color(0.16f, 0.55f, 0.50f), roughness: 0.7f);
    private static readonly StandardMaterial3D TrailMaterial = MakeMaterial(new Color(0.93f, 0.88f, 0.68f), roughness: 0.8f);
    private static readonly StandardMaterial3D WallMaterial = MakeMaterial(new Color(0.83f, 0.60f, 0.18f), metallic: 0.35f, roughness: 0.35f);
    private static readonly StandardMaterial3D BaseMaterial = MakeMaterial(new Color(0.16f, 0.15f, 0.13f), roughness: 0.9f);
    private static readonly StandardMaterial3D CopterMaterial = MakeMaterial(new Color(0.10f, 0.72f, 0.78f), metallic: 0.25f, roughness: 0.3f);
    private static readonly StandardMaterial3D RotorMaterial = MakeMaterial(new Color(0.95f, 0.95f, 0.95f), roughness: 0.4f);
    private static readonly StandardMaterial3D MineMaterial = MakeMaterial(new Color(0.92f, 0.75f, 0.72f), roughness: 0.5f);
    private static readonly StandardMaterial3D SpikeMaterial = MakeMaterial(new Color(0.85f, 0.45f, 0.50f), roughness: 0.5f);

    private static readonly Color[] BallColors =
    {
        new(0.25f, 0.80f, 0.45f),
        new(0.65f, 0.40f, 0.90f),
        new(0.90f, 0.30f, 0.55f),
    };

    private static StandardMaterial3D MakeMaterial(Color color, float metallic = 0.0f, float roughness = 0.8f)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness,
        };
    }

    public override void _Ready()
    {
        _fillLabel = GetNode<Label>("HUD/FillLabel");
        _livesLabel = GetNode<Label>("HUD/LivesLabel");
        _statusLabel = GetNode<Label>("HUD/StatusLabel");

        // Angled top-down camera, like the AirXonix reference.
        var camera = GetNode<Camera3D>("Camera3D");
        camera.Position = new Vector3(0, 32, 36);
        camera.LookAt(Vector3.Zero, Vector3.Up);

        var sun = GetNode<DirectionalLight3D>("Sun");
        sun.RotationDegrees = new Vector3(-55, -25, 0);
        sun.ShadowEnabled = true;

        _game = new Game(Levels.Level1());
        BuildBoard();
        BuildCopter();
        BuildEnemies();
        SyncAll();

        // Headless check, same idea as the console --selftest:
        //   godot --headless --path . -- --selftest
        // Runs a scripted rectangle, prints PASS/FAIL lines, then quits.
        if (OS.GetCmdlineUserArgs().Contains("--selftest"))
        {
            CallDeferred(nameof(RunSelfTest));
        }
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;

        // Rotor spins; the copter bobs gently while it hovers.
        _rotorNode.RotateY((float)delta * 12.0f);
        var copterPos = _copterNode.Position;
        _copterNode.Position = new Vector3(copterPos.X, 0.75f + Mathf.Sin(_time * 3.0f) * 0.06f, copterPos.Z);

        // Enemies move on a timer, not per keypress (same rule as the console).
        _tickTimer += (float)delta;
        if (_tickTimer >= TickIntervalSeconds)
        {
            _tickTimer -= TickIntervalSeconds;
            if (_game.State == GameState.Playing)
            {
                _game.Tick();
                SyncAll();
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Up:
            case Key.W:
                Move(Direction.Up);
                break;
            case Key.Down:
            case Key.S:
                Move(Direction.Down);
                break;
            case Key.Left:
            case Key.A:
                Move(Direction.Left);
                break;
            case Key.Right:
            case Key.D:
                Move(Direction.Right);
                break;
            case Key.R:
                Restart();
                break;
            case Key.Escape:
            case Key.Q:
                GetTree().Quit();
                break;
        }
    }

    private void Move(Direction direction)
    {
        if (_game.State != GameState.Playing)
        {
            return;
        }

        _game.Step(direction);
        SyncAll();
    }

    private void Restart()
    {
        _game = new Game(Levels.Level1());
        _tickTimer = 0;
        SyncAll();
    }

    private void BuildBoard()
    {
        var board = _game.Board;

        var platform = new MeshInstance3D { Mesh = BaseMesh };
        platform.SetSurfaceOverrideMaterial(0, BaseMaterial);
        platform.Position = new Vector3(0, -0.31f, 0);
        AddChild(platform);

        _tileNodes = new MeshInstance3D[board.Width, board.Height];
        for (var x = 0; x < board.Width; x++)
        {
            for (var y = 0; y < board.Height; y++)
            {
                var pos = new Position(x, y);
                var isWall = board.GetTile(pos) == Tile.Wall;
                var node = new MeshInstance3D { Mesh = isWall ? WallMesh : TileMesh };
                // Walls sit on top of the tiles (tile top is y = 0.06).
                node.Position = WorldPosition(pos, isWall ? 0.41f : 0.0f);
                AddChild(node);
                _tileNodes[x, y] = node;
            }
        }
    }

    private void BuildCopter()
    {
        _copterNode = new Node3D();

        var body = new MeshInstance3D { Mesh = CopterBodyMesh };
        body.SetSurfaceOverrideMaterial(0, CopterMaterial);
        _copterNode.AddChild(body);

        var tail = new MeshInstance3D { Mesh = TailMesh };
        tail.SetSurfaceOverrideMaterial(0, CopterMaterial);
        tail.Position = new Vector3(0, 0.05f, -0.55f);
        _copterNode.AddChild(tail);

        _rotorNode = new Node3D { Position = new Vector3(0, 0.48f, 0) };
        var rotor = new MeshInstance3D { Mesh = RotorMesh };
        rotor.SetSurfaceOverrideMaterial(0, RotorMaterial);
        _rotorNode.AddChild(rotor);
        _copterNode.AddChild(_rotorNode);

        AddChild(_copterNode);
    }

    private void BuildEnemies()
    {
        var ballIndex = 0;
        foreach (var enemy in _game.Enemies)
        {
            Node3D node;
            if (enemy.Kind == EnemyKind.Ball)
            {
                var ball = new MeshInstance3D { Mesh = BallMesh };
                ball.SetSurfaceOverrideMaterial(0, MakeMaterial(BallColors[ballIndex % BallColors.Length], metallic: 0.6f, roughness: 0.15f));
                ballIndex++;
                node = new Node3D();
                node.AddChild(ball);
            }
            else
            {
                node = BuildMine();
            }

            AddChild(node);
            _enemyNodes.Add(node);
        }
    }

    /// <summary>A spiky mine: a pale core with six cones pointing outwards.</summary>
    private static Node3D BuildMine()
    {
        var mine = new Node3D();

        var core = new MeshInstance3D { Mesh = MineCoreMesh };
        core.SetSurfaceOverrideMaterial(0, MineMaterial);
        mine.AddChild(core);

        var spikes = new (Vector3 Position, Vector3 Rotation)[]
        {
            (new Vector3(0, 0.32f, 0), Vector3.Zero),
            (new Vector3(0, -0.32f, 0), new Vector3(Mathf.Pi, 0, 0)),
            (new Vector3(0.32f, 0, 0), new Vector3(0, 0, -Mathf.Pi / 2)),
            (new Vector3(-0.32f, 0, 0), new Vector3(0, 0, Mathf.Pi / 2)),
            (new Vector3(0, 0, 0.32f), new Vector3(Mathf.Pi / 2, 0, 0)),
            (new Vector3(0, 0, -0.32f), new Vector3(-Mathf.Pi / 2, 0, 0)),
        };
        foreach (var (position, rotation) in spikes)
        {
            var spike = new MeshInstance3D { Mesh = SpikeMesh };
            spike.SetSurfaceOverrideMaterial(0, SpikeMaterial);
            spike.Position = position;
            spike.Rotation = rotation;
            mine.AddChild(spike);
        }

        return mine;
    }

    /// <summary>
    /// Push the whole Game state into the scene: tile colours, copter and
    /// enemy positions, and the HUD. Called after every move, tick and restart.
    /// </summary>
    private void SyncAll()
    {
        var board = _game.Board;
        for (var x = 0; x < board.Width; x++)
        {
            for (var y = 0; y < board.Height; y++)
            {
                var tile = board.GetTile(new Position(x, y));
                _tileNodes[x, y].SetSurfaceOverrideMaterial(0, tile switch
                {
                    Tile.Wall => WallMaterial,
                    Tile.Claimed => ClaimedMaterial,
                    Tile.Trail => TrailMaterial,
                    _ => EmptyMaterial,
                });
            }
        }

        var copterWorld = WorldPosition(_game.Copter.Position, 0.75f);
        _copterNode.Position = copterWorld;

        for (var i = 0; i < _game.Enemies.Count; i++)
        {
            _enemyNodes[i].Position = WorldPosition(_game.Enemies[i].Position, 0.5f);
        }

        _fillLabel.Text = $"Filled: {_game.FilledPercent}%  (target {_game.Level.TargetPercent}%)";
        _livesLabel.Text = "Lives: "
            + new string('♥', _game.Lives)
            + new string('♡', _game.Level.StartingLives - _game.Lives);
        _statusLabel.Text = _game.State switch
        {
            GameState.Won => "You win! 60% claimed — press R to play again",
            GameState.GameOver => "Game Over — press R to restart",
            _ => "Flying!",
        };
    }

    /// <summary>Tile (x, y) to world space, board centred on the origin.</summary>
    private static Vector3 WorldPosition(Position tile, float height)
    {
        return new Vector3(tile.X - 19.5f, height, tile.Y - 11.5f);
    }

    /// <summary>
    /// Scripted end-to-end check of the wired-up Game (run with -- --selftest).
    /// Walks a small rectangle in the clear bottom-left corner — left along
    /// the bottom border, up 4, right 4, down 4 back onto the border — which
    /// must claim 9 interior tiles + 11 trail tiles = 20 tiles (2% of 801).
    /// Then restarts and ticks the enemies 20 times; the copter sits on the
    /// safe border, so no life may be lost. Prints PASS/FAIL and quits.
    /// </summary>
    private void RunSelfTest()
    {
        var failures = new List<string>();
        void Check(bool ok, string name)
        {
            GD.Print((ok ? "PASS " : "FAIL ") + name);
            if (!ok)
            {
                failures.Add(name);
            }
        }

        Check(_game.Board.ClaimableTiles == 801, "claimable tiles == 801");
        Check(_game.FilledPercent == 0, "starts at 0%");
        Check(_game.Lives == 3, "starts with 3 lives");
        Check(_game.State == GameState.Playing, "starts Playing");

        for (var i = 0; i < 10; i++)
        {
            _game.Step(Direction.Left);
        }

        for (var i = 0; i < 4; i++)
        {
            _game.Step(Direction.Up);
        }

        for (var i = 0; i < 4; i++)
        {
            _game.Step(Direction.Right);
        }

        for (var i = 0; i < 4; i++)
        {
            _game.Step(Direction.Down);
        }

        GD.Print($"Filled after rectangle: {_game.FilledPercent}% ({_game.Board.ClaimedTiles} tiles)");
        Check(_game.Board.ClaimedTiles == 20, "rectangle claims 20 tiles");
        Check(_game.FilledPercent == 2, "rectangle fills 2%");
        Check(_game.State == GameState.Playing, "still Playing after claim");

        Restart();
        Check(_game.FilledPercent == 0, "restart resets to 0%");
        Check(_game.Lives == 3, "restart restores 3 lives");

        for (var i = 0; i < 20; i++)
        {
            _game.Tick();
        }

        Check(_game.Lives == 3, "no life lost in 20 enemy ticks");
        Check(_game.State == GameState.Playing, "still Playing after ticks");

        GD.Print(failures.Count == 0 ? "SELFTEST PASSED" : $"SELFTEST FAILED ({failures.Count} failures)");
        GetTree().Quit();
    }
}
