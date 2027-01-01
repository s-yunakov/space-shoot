using Microsoft.Maui.Controls.Shapes;

namespace SpaceShoot
{
    public partial class MainPage : ContentPage
    {
        private Player player;
        private List<Enemy> enemies = new();
        private Dictionary<Enemy, Border> fastEnemyGlows = new();
        private Dictionary<Enemy, double> fastEnemyGlowPhases = new();
        private HashSet<Enemy> animatingFastEnemyGlows = new();
        private List<Bullet> bullets = new();
        private List<PowerUp> powerUps = new();
        private Dictionary<Enemy, BoxView> enemyHealthBars = new();
        private IDispatcherTimer gameTimer;
        private IDispatcherTimer enemySpawnTimer;
        private IDispatcherTimer powerUpSpawnTimer;

        private int score = 0;
        private int highScore = 0;
        private int lives = 3;
        private bool isGameRunning = false;
        private bool isGamePaused = false;
        private WeaponType currentWeapon = WeaponType.Single;

        private const int MaxBullets = 15;
        private const int MaxEnemies = 20;
        private const int MaxLives = 5;
        private double canvasWidth;
        private double canvasHeight;
        private double lastPanX = 0;
        private double lastPanY = 0;
        private double pausedTripleShotSeconds = 0;
        private double pausedShieldSeconds = 0;
        private DateTime playerInvulnerableUntil = DateTime.MinValue;
        private const double InvulnerabilitySeconds = 1.5;
        private DateTime tripleShotUntil = DateTime.MinValue;
        private const double TripleShotDurationSeconds = 10;
        private int lastDisplayedTripleSeconds = -1;
        private DateTime shieldUntil = DateTime.MinValue;
        private const double ShieldDurationSeconds = 5;
        private Microsoft.Maui.Controls.Shapes.Ellipse shieldVisual;

        public int Score
        {
            get { return score; }
            set
            {
                score = value;

                if (score > highScore)
                {
                    highScore = score;
                    Preferences.Default.Set("HighScore", highScore);
                }

                OnPropertyChanged();
            }
        }

        public MainPage()
        {
            InitializeComponent();
            highScore = Preferences.Default.Get("HighScore", 0);
            InitialiseTimersandGestures();
            BindingContext = this;
        }

        public void InitialiseTimersandGestures()
        {
            // Add pan gesture for continuous movement
            var panGesture = new PanGestureRecognizer();
            panGesture.PanUpdated += OnPanUpdated;
            GameCanvas.GestureRecognizers.Add(panGesture);

            // Keep tap gesture for shooting
            var tapGesture = new TapGestureRecognizer();
            tapGesture.Tapped += OnCanvasTapped;
            GameCanvas.GestureRecognizers.Add(tapGesture);

            // Setup game loop timer using DispatcherTimer (60 FPS)
            gameTimer = Dispatcher.CreateTimer();
            gameTimer.Interval = TimeSpan.FromMilliseconds(16);
            gameTimer.Tick += OnGameTick;
            gameTimer.IsRepeating = true;

            enemySpawnTimer = Dispatcher.CreateTimer();
            enemySpawnTimer.Interval = TimeSpan.FromSeconds(2);
            enemySpawnTimer.Tick += OnEnemySpawn;
            enemySpawnTimer.IsRepeating = true;

            powerUpSpawnTimer = Dispatcher.CreateTimer();
            powerUpSpawnTimer.Interval = TimeSpan.FromSeconds(12);
            powerUpSpawnTimer.Tick += OnPowerUpSpawn;
            powerUpSpawnTimer.IsRepeating = true;
        }

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);
            if (width > 0 && height > 0)
            {
                canvasWidth = width;
                canvasHeight = height - 65; // Account for header
            }
        }

        private void OnStartClicked(object sender, EventArgs e)
        {
            StartGame();

            isGamePaused = false;
            PauseButton.Text = "PAUSE";
            PauseButton.IsVisible = true;
        }

        private void OnPlayAgainClicked(object sender, EventArgs e)
        {
            StartGame();
        }

        private void StartGame()
        {
            if (isGameRunning) return;

            isGameRunning = true;
            score = 0;
            lives = 3;
            currentWeapon = WeaponType.Single;
            tripleShotUntil = DateTime.MinValue;
            shieldUntil = DateTime.MinValue;
            playerInvulnerableUntil = DateTime.MinValue;
            enemySpawnTimer.Interval = TimeSpan.FromSeconds(2);
            enemies.Clear();
            bullets.Clear();
            powerUps.Clear();
            GameCanvas.Children.Clear();
            shieldVisual = null;
            GameOverOverlay.IsVisible = false;
            StartButton.IsEnabled = false;
            gameTimer.Start();
            enemySpawnTimer.Start();
            powerUpSpawnTimer.Start();

            UpdateUI();

            // Create player in center
            player = new Player(canvasWidth / 2, canvasHeight / 2);
            GameCanvas.Children.Add(player.Visual);
            AbsoluteLayout.SetLayoutBounds(player.Visual,
                new Rect(player.X - player.Size / 2, player.Y - player.Size / 2, player.Size, player.Size));


        }

        private void OnGameTick(object sender, EventArgs e)
        {
            if (!isGameRunning)
                return;

            if (isGamePaused)
                return;

            // Check if temporary Triple Shot has expired
            if (tripleShotUntil != DateTime.MinValue &&
                DateTime.Now >= tripleShotUntil)
            {
                tripleShotUntil = DateTime.MinValue;
                lastDisplayedTripleSeconds = -1;

                UpdateWeapon();
                UpdateUI();
            }

            UpdateTripleShotCountdown();

            if (shieldUntil != DateTime.MinValue &&
                DateTime.Now >= shieldUntil)
            {
                shieldUntil = DateTime.MinValue;
            }

            UpdateShieldVisual();

            // Remove expired power-ups
            for (int i = powerUps.Count - 1; i >= 0; i--)
            {
                if (DateTime.Now >= powerUps[i].ExpiresAt)
                {
                    GameCanvas.Children.Remove(powerUps[i].Visual);
                    powerUps.RemoveAt(i);
                }
            }

            // Check collision with power-ups
            for (int i = powerUps.Count - 1; i >= 0; i--)
            {
                if (CheckCollision(
                        player.X,
                        player.Y,
                        player.Size,
                        powerUps[i].X,
                        powerUps[i].Y,
                        powerUps[i].Size))
                {
                    PowerUp powerUp = powerUps[i];

                    GameCanvas.Children.Remove(powerUp.Visual);
                    powerUps.RemoveAt(i);

                    if (powerUp.Type == PowerUpType.TripleShot)
                    {
                        tripleShotUntil = DateTime.Now.AddSeconds(
                            TripleShotDurationSeconds);

                        lastDisplayedTripleSeconds = -1;

                        UpdateWeapon();

                        _ = ShowPowerUpMessage(
                            "TRIPLE SHOT!",
                            powerUp.X,
                            powerUp.Y,
                            Colors.OrangeRed);
                    }
                    else if (powerUp.Type == PowerUpType.ExtraLife)
                    {
                        if (lives < MaxLives)
                        {
                            lives++;

                            _ = ShowPowerUpMessage(
                                "+1 LIFE",
                                powerUp.X,
                                powerUp.Y,
                                Colors.LimeGreen);
                        }
                        else
                        {
                            _ = ShowPowerUpMessage(
                                "MAX LIVES",
                                powerUp.X,
                                powerUp.Y,
                                Colors.Gold);
                        }
                    }
                    else if (powerUp.Type == PowerUpType.Shield)
                    {
                        shieldUntil = DateTime.Now.AddSeconds(
                            ShieldDurationSeconds);

                        _ = ShowPowerUpMessage(
                            "SHIELD ACTIVATED!",
                            powerUp.X,
                            powerUp.Y,
                            Colors.DeepSkyBlue);
                    }

                    UpdateUI();
                }
            }

            // Update all bullets
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                bullets[i].Update();

                AbsoluteLayout.SetLayoutBounds(
                    bullets[i].Visual,
                    new Rect(
                        bullets[i].X - 3,
                        bullets[i].Y - 10,
                        6,
                        20));

                if (!bullets[i].IsOnScreen(canvasWidth, canvasHeight))
                {
                    GameCanvas.Children.Remove(bullets[i].Visual);
                    bullets.RemoveAt(i);
                }
            }

            // Update all enemies
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                if (enemies[i].Type == EnemyType.Fast)
                {
                    enemies[i].UpdateChase(player.X, player.Y);
                    enemies[i].UpdateDash();

                    if (enemies[i].DashJustStarted)
                    {
                        _ = AnimateDashStart(enemies[i].Visual);
                    }
                    else
                    {
                        enemies[i].Visual.Opacity = 0.75;
                        enemies[i].Visual.Scale = 1.0;

                        if (fastEnemyGlows.TryGetValue(enemies[i], out var glow))
                        {
                            glow.CancelAnimations();

                            GameCanvas.Children.Remove(glow);
                            fastEnemyGlows.Remove(enemies[i]);
                            animatingFastEnemyGlows.Remove(enemies[i]);
                        }
                    }

                    if (enemies[i].IsDashing)
                    {
                        enemies[i].Visual.Opacity = 1.0;


                        CreateFastEnemyGlow(enemies[i]);

                        //_ = AnimateFastEnemyGlow(enemies[i], fastEnemyGlows[enemies[i]]);

                        var glow = fastEnemyGlows[enemies[i]];
                        var enemyBounds = AbsoluteLayout.GetLayoutBounds(enemies[i].Visual);

                        double glowSize = enemies[i].Size * 2.0;

                        AbsoluteLayout.SetLayoutBounds(
                            glow,
                            new Rect(
                                enemyBounds.X + enemyBounds.Width / 2 - glowSize / 2,
                                enemyBounds.Y + enemyBounds.Height / 2 - glowSize / 2,
                                glowSize,
                                glowSize));

                        if (!fastEnemyGlowPhases.ContainsKey(enemies[i]))
{
    fastEnemyGlowPhases[enemies[i]] = 0;
}

double phase = fastEnemyGlowPhases[enemies[i]];

double pulse = 1.0 + 0.15 * Math.Sin(phase);

glow.Scale = pulse;

fastEnemyGlowPhases[enemies[i]] = phase + 0.15;
                    }
                    else
                    {
                        enemies[i].Visual.Opacity = 0.75;
                        enemies[i].Visual.Scale = 1.0;

                        if (fastEnemyGlows.TryGetValue(enemies[i], out var glow))
                        {
                            glow.CancelAnimations();

                            GameCanvas.Children.Remove(glow);
                            fastEnemyGlows.Remove(enemies[i]);
                            animatingFastEnemyGlows.Remove(enemies[i]);
                        }
                    }
                }

                enemies[i].Update(canvasWidth, canvasHeight);

                AbsoluteLayout.SetLayoutBounds(
                    enemies[i].Visual,
                    new Rect(
                        enemies[i].X - enemies[i].Size / 2,
                        enemies[i].Y - enemies[i].Size / 2,
                        enemies[i].Size,
                        enemies[i].Size));

                if (enemyHealthBars.TryGetValue(enemies[i], out var healthBar))
                {
                    AbsoluteLayout.SetLayoutBounds(
                        healthBar,
                        new Rect(
                            enemies[i].X - enemies[i].Size / 2,
                            enemies[i].Y - enemies[i].Size / 2 - 8,
                            enemies[i].Size,
                            4));
                }

                // Shield destroys enemies on contact without damage
                if (DateTime.Now < shieldUntil &&
                                    CheckCollision(
                                        player.X,
                                        player.Y,
                                        player.Size,
                                        enemies[i].X,
                                        enemies[i].Y,
                                        enemies[i].Size))
                {
                    var enemyVisual = enemies[i].Visual;
                    double explosionX = enemies[i].X;
                    double explosionY = enemies[i].Y;
                    double explosionSize = enemies[i].Size;

                    if (fastEnemyGlows.TryGetValue(enemies[i], out var glow))
                    {
                        glow.CancelAnimations();

                        GameCanvas.Children.Remove(glow);
                        fastEnemyGlows.Remove(enemies[i]);
                        animatingFastEnemyGlows.Remove(enemies[i]);
                    }

                    enemies.RemoveAt(i);

                    _ = CreateExplosion(
                        explosionX,
                        explosionY,
                        explosionSize);

                    _ = AnimateEnemyHit(enemyVisual);

                    continue;
                }

                // Check collision with player
                if (DateTime.Now >= playerInvulnerableUntil &&
                    CheckCollision(
                        player.X,
                        player.Y,
                        player.Size,
                        enemies[i].X,
                        enemies[i].Y,
                        enemies[i].Size))
                {
                    if (fastEnemyGlows.TryGetValue(enemies[i], out var glow))
                    {
                        glow.CancelAnimations();

                        GameCanvas.Children.Remove(glow);
                        fastEnemyGlows.Remove(enemies[i]);
                        animatingFastEnemyGlows.Remove(enemies[i]);
                    }

                    GameCanvas.Children.Remove(enemies[i].Visual);
                    enemies.RemoveAt(i);

                    LoseLife();

                    playerInvulnerableUntil =
                        DateTime.Now.AddSeconds(InvulnerabilitySeconds);

                    _ = AnimatePlayerDamage();

                    continue;
                }

                // Check collision with bullets
                for (int j = bullets.Count - 1; j >= 0; j--)
                {
                    if (CheckCollision(
                            enemies[i].X,
                            enemies[i].Y,
                            enemies[i].Size,
                            bullets[j].X,
                            bullets[j].Y,
                            bullets[j].Visual.WidthRequest))
                    {
                        GameCanvas.Children.Remove(bullets[j].Visual);
                        bullets.RemoveAt(j);

                        enemies[i].Health--;

                        if (enemyHealthBars.TryGetValue(enemies[i], out var currentHealthBar))
                        {
                            double healthPercent =
                                (double)enemies[i].Health / enemies[i].MaxHealth;

                            double barWidth = enemies[i].Size * healthPercent;

                            if (healthPercent > 0.5)
                            {
                                currentHealthBar.Color = Colors.LimeGreen;
                            }
                            else if (healthPercent > 0.25)
                            {
                                currentHealthBar.Color = Colors.Yellow;
                            }
                            else
                            {
                                currentHealthBar.Color = Colors.Red;
                            }

                            AbsoluteLayout.SetLayoutBounds(
                                currentHealthBar,
                                new Rect(
                                    enemies[i].X - enemies[i].Size / 2,
                                    enemies[i].Y - enemies[i].Size / 2 - 8,
                                    barWidth,
                                    4));
                        }

                        if (enemies[i].Health > 0)
                        {
                            if (enemies[i].Type != EnemyType.Fast)
                            {
                                _ = AnimateEnemyDamage(enemies[i].Visual);
                            }
                        }
                        else
                        {
                            var enemyVisual = enemies[i].Visual;
                            double explosionX = enemies[i].X;
                            double explosionY = enemies[i].Y;
                            double explosionSize = enemies[i].Size;
                            int scoreValue = enemies[i].ScoreValue;

                            if (enemyHealthBars.TryGetValue(enemies[i], out var barToRemove))
                            {
                                GameCanvas.Children.Remove(barToRemove);
                                enemyHealthBars.Remove(enemies[i]);
                            }

                            enemies.RemoveAt(i);

                            _ = CreateExplosion(explosionX, explosionY, explosionSize);
                            _ = AnimateEnemyHit(enemyVisual);

                            Score += scoreValue;
                            UpdateDifficulty();
                            UpdateWeapon();
                            UpdateUI();

                            break;
                        }
                    }
                }
            }
        }

        private void OnEnemySpawn(object sender, EventArgs e)
        {
            if (!isGameRunning) return;
            SpawnEnemy();
        }

        private void SpawnEnemy()
        {
            if (!isGameRunning)
                return;

            if (enemies.Count >= MaxEnemies)
                return;

            Random rand = new Random();
            double x, y;

            // Spawn at random edge of screen
            int edge = rand.Next(4);
            switch (edge)
            {
                case 0: // Top
                    x = rand.NextDouble() * canvasWidth;
                    y = 0;
                    break;
                case 1: // Right
                    x = canvasWidth;
                    y = rand.NextDouble() * canvasHeight;
                    break;
                case 2: // Bottom
                    x = rand.NextDouble() * canvasWidth;
                    y = canvasHeight;
                    break;
                default: // Left
                    x = 0;
                    y = rand.NextDouble() * canvasHeight;
                    break;
            }

            Enemy enemy;
            enemy = new Enemy(x, y);
            enemies.Add(enemy);
            GameCanvas.Children.Add(enemy.Visual);

            if (enemy.Type == EnemyType.Fast)
            {
                _ = AnimateFastEnemy(enemy.Visual);
                _ = CreateFastEnemyTrail(enemy);
            }

            AbsoluteLayout.SetLayoutBounds(
                enemy.Visual,
                new Rect(
                    enemy.X - enemy.Size / 2,
                    enemy.Y - enemy.Size / 2,
                    enemy.Size,
                    enemy.Size));

            if (enemy.Type == EnemyType.Armored)
            {
                var healthBar = new BoxView
                {
                    Color = Colors.LimeGreen,
                    HeightRequest = 4,
                    WidthRequest = enemy.Size,
                    InputTransparent = true,
                    ZIndex = 10,
                    Opacity = 0
                };

                enemyHealthBars[enemy] = healthBar;
                GameCanvas.Children.Add(healthBar);
                _ = healthBar.FadeTo(1, 300);

                AbsoluteLayout.SetLayoutBounds(
                    healthBar,
                    new Rect(
                        enemy.X - enemy.Size / 2,
                        enemy.Y - enemy.Size / 2 - 8,
                        enemy.Size,
                        4));
            }
        }

        private void OnPanUpdated(object sender, PanUpdatedEventArgs e)
        {
            if (!isGameRunning || isGamePaused)
                return;

            switch (e.StatusType)
            {
                case GestureStatus.Started:
                    // Reset tracking at start of gesture
                    lastPanX = e.TotalX;
                    lastPanY = e.TotalY;
                    break;

                case GestureStatus.Running:
                    {
                        // Only move by the *change* in pan, not the total
                        // Divide by 2 to reduce sensitivity
                        double deltaX = (e.TotalX - lastPanX) / 2;
                        double deltaY = (e.TotalY - lastPanY) / 2;

                        lastPanX = e.TotalX;
                        lastPanY = e.TotalY;

                        double newX = player.X + deltaX;
                        double newY = player.Y + deltaY;

                        newX = Math.Clamp(
                            newX,
                            player.Size / 2,
                            canvasWidth - player.Size / 2);

                        newY = Math.Clamp(
                            newY,
                            player.Size / 2,
                            canvasHeight - player.Size / 2);

                        MovePlayer(newX, newY);
                        break;
                    }

                case GestureStatus.Completed:
                    break;
            }
        }

        private void OnCanvasTapped(object sender, TappedEventArgs e)
        {
            if (!isGameRunning || isGamePaused)
                return;

            // Tap to shoot in direction of tap
            Point? position = e.GetPosition(GameCanvas);

            if (position.HasValue)
            {
                ShootTowards(position.Value.X, position.Value.Y);
            }
        }

        private void MovePlayer(double targetX, double targetY)
        {
            player.MoveTo(targetX, targetY);
            AbsoluteLayout.SetLayoutBounds(player.Visual,
                new Rect(player.X - player.Size / 2, player.Y - player.Size / 2, player.Size, player.Size));
        }

        private void ShootTowards(double targetX, double targetY)
        {
            if (bullets.Count >= MaxBullets)
                return;

            // Calculate direction to tap point
            double dx = targetX - player.X;
            double dy = targetY - player.Y;

            double distance = Math.Sqrt(dx * dx + dy * dy);

            if (distance <= 0)
                return;

            double directionX = dx / distance;
            double directionY = dy / distance;

            double angle = Math.Atan2(directionY, directionX) * 180 / Math.PI + 90;
            player.RotatePlayer(angle);

            switch (currentWeapon)
            {
                case WeaponType.Single:
                    ShootBullet(directionX, directionY);
                    break;

                case WeaponType.Double:
                    ShootBulletWithSpread(directionX, directionY, 10);
                    ShootBulletWithSpread(directionX, directionY, -10);
                    break;

                case WeaponType.Triple:
                    ShootBulletWithSpread(directionX, directionY, 0);
                    ShootBulletWithSpread(directionX, directionY, 10);
                    ShootBulletWithSpread(directionX, directionY, -10);
                    break;
            }
        }

        private void ShootBullet(double directionX, double directionY)
        {
            if (bullets.Count >= MaxBullets)
                return;

            Bullet bullet = new Bullet(
                player.X,
                player.Y,
                directionX,
                directionY);

            bullets.Add(bullet);
            GameCanvas.Children.Add(bullet.Visual);

            AbsoluteLayout.SetLayoutBounds(
                bullet.Visual,
                new Rect(
                    bullet.X - 3,
                    bullet.Y - 10,
                    6,
                    20));
        }

        private void ShootBulletWithSpread(
            double directionX,
            double directionY,
            double angleDegrees)
            {
                if (bullets.Count >= MaxBullets)
                    return;

                double angle = angleDegrees * Math.PI / 180.0;

                double rotatedX =
                    directionX * Math.Cos(angle) -
                    directionY * Math.Sin(angle);

                double rotatedY =
                    directionX * Math.Sin(angle) +
                    directionY * Math.Cos(angle);

                ShootBullet(rotatedX, rotatedY);
            }

        private bool CheckCollision(double x1, double y1, double size1,
                           double x2, double y2, double size2)
        {
            double distance = Math.Sqrt(Math.Pow(x2 - x1, 2) + Math.Pow(y2 - y1, 2));
            return distance < (size1 + size2) / 2;
        }

        private async Task AnimateEnemyHit(View enemyVisual)
        {
            if (enemyVisual == null)
                return;

            enemyVisual.CancelAnimations();

            try
            {
                await Task.WhenAll(
                    enemyVisual.ScaleTo(1.4, 120, Easing.CubicOut),
                    enemyVisual.FadeTo(0, 180, Easing.CubicIn)
                );
            }
            finally
            {
                GameCanvas.Children.Remove(enemyVisual);
            }
        }

        private async Task AnimateEnemyDamage(View enemyVisual)
        {
            if (enemyVisual == null)
                return;

            try
            {
                enemyVisual.Opacity = 0.4;
                await Task.Delay(100);

                enemyVisual.Opacity = 1.0;
            }
            catch (Exception)
            {
                // Ignore animation errors if the visual is removed.
            }
        }

        private async Task AnimateDashStart(View enemyVisual)
        {
            try
            {
                await enemyVisual.ScaleTo(1.5, 120, Easing.CubicOut);
                await enemyVisual.ScaleTo(1.25, 180, Easing.CubicIn);
            }
            catch (Exception)
            {
                // Ignore animation errors if the enemy is removed.
            }
        }

        private async Task AnimateDashEnd(View enemyVisual)
        {
            try
            {
                double centerX = AbsoluteLayout.GetLayoutBounds(enemyVisual).X
                                 + enemyVisual.WidthRequest / 2;

                double centerY = AbsoluteLayout.GetLayoutBounds(enemyVisual).Y
                                 + enemyVisual.HeightRequest / 2;

                double startSize = enemyVisual.WidthRequest;

                var shockwave = new Border
                {
                    Stroke = Colors.DeepSkyBlue,
                    StrokeThickness = 3,
                    BackgroundColor = Colors.Transparent,
                    WidthRequest = startSize,
                    HeightRequest = startSize,
                    StrokeShape = new RoundRectangle
                    {
                        CornerRadius = (float)(startSize / 2)
                    },
                    Opacity = 0.9,
                    InputTransparent = true,
                    ZIndex = -1
                };

                GameCanvas.Children.Add(shockwave);

                AbsoluteLayout.SetLayoutBounds(
                    shockwave,
                    new Rect(
                        centerX - startSize / 2,
                        centerY - startSize / 2,
                        startSize,
                        startSize));

                var waveAnimation = Task.WhenAll(
                    shockwave.FadeTo(0, 400, Easing.CubicOut),
                    shockwave.ScaleTo(2.5, 400, Easing.CubicOut),
                    enemyVisual.ScaleTo(1.5, 100, Easing.CubicOut)
                );

                var firstAnimation = waveAnimation;

                var secondShockwave = new Border
                {
                    Stroke = Colors.Aqua,
                    StrokeThickness = 3,
                    BackgroundColor = Colors.Transparent,
                    WidthRequest = startSize * 1.4,
                    HeightRequest = startSize * 1.4,
                    StrokeShape = new RoundRectangle
                    {
                        CornerRadius = (float)(startSize * 0.7)
                    },
                    Opacity = 0.95,
                    InputTransparent = true,
                    ZIndex = -1
                };

                GameCanvas.Children.Add(secondShockwave);

                double secondSize = startSize * 1.4;

                AbsoluteLayout.SetLayoutBounds(
                    secondShockwave,
                    new Rect(
                        centerX - secondSize / 2,
                        centerY - secondSize / 2,
                        secondSize,
                        secondSize));

                await Task.Delay(140);

                var secondAnimation = Task.WhenAll(
                    secondShockwave.FadeTo(0, 550, Easing.CubicOut),
                    secondShockwave.ScaleTo(3.2, 550, Easing.CubicOut)
                );

                await Task.WhenAll(firstAnimation, secondAnimation);

                await enemyVisual.ScaleTo(1.0, 150);

                GameCanvas.Children.Remove(shockwave);
                GameCanvas.Children.Remove(secondShockwave);
            }
            catch (Exception)
            {
                // Ignore animation errors if the enemy is removed.
            }
        }

        private void CreateFastEnemyGlow(Enemy enemy)
        {
            if (fastEnemyGlows.ContainsKey(enemy))
                return;

            var glow = new Border
            {
                Stroke = Colors.DeepSkyBlue,
                StrokeThickness = 4,
                BackgroundColor = Colors.Transparent,
                WidthRequest = enemy.Size * 2.0,
                HeightRequest = enemy.Size * 2.0,
                StrokeShape = new RoundRectangle
                {
                    CornerRadius = (float)(enemy.Size * 0.9)
                },
                Opacity = 0,
                InputTransparent = true,
                ZIndex = -1
            };

            GameCanvas.Children.Add(glow);
            fastEnemyGlows[enemy] = glow;

            _ = glow.FadeTo(0.9, 250, Easing.CubicOut);
        }

        private async Task AnimateFastEnemyGlow(Enemy enemy, Border glow)
        {
            if (!animatingFastEnemyGlows.Add(enemy))
                return;

            try
            {
                while (isGameRunning &&
                       GameCanvas.Children.Contains(glow) &&
                       fastEnemyGlows.ContainsKey(enemy))
                {
                    if (isGamePaused)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    await glow.FadeTo(0.3, 300, Easing.SinInOut);

                    if (!GameCanvas.Children.Contains(glow))
                        break;

                    await glow.FadeTo(0.8, 300, Easing.SinInOut);
                }
            }
            catch (Exception)
            {
                // Ignore animation errors.
            }
            finally
            {
                animatingFastEnemyGlows.Remove(enemy);
            }
        }

        private async Task AnimateFastEnemy(View enemyVisual)
        {
            try
            {
                while (isGameRunning &&
                       enemies.Any(enemy => enemy.Visual == enemyVisual))
                {
                    if (isGamePaused)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    await enemyVisual.FadeTo(0.4, 300);

                    if (isGamePaused)
                        continue;

                    await enemyVisual.FadeTo(0.9, 300);
                }
            }
            catch (Exception)
            {
                // Ignore animation errors if the enemy is removed.
            }
        }

        private async Task CreateFastEnemyTrail(Enemy enemy)
        {
            try
            {
                while (isGameRunning &&
                       GameCanvas.Children.Contains(enemy.Visual))
                {
                    if (isGamePaused)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    bool isDashing = enemy.IsDashing;

                    var trail = new BoxView
                    {
                        Color = isDashing ? Colors.DeepSkyBlue : Colors.LightBlue,
                        WidthRequest = enemy.Size * (isDashing ? 1.0 : 0.5),
                        HeightRequest = isDashing ? 9 : 5,
                        Opacity = isDashing ? 0.9 : 0.5,
                        Rotation = 0,
                        InputTransparent = true,
                        ZIndex = -1
                    };

                    GameCanvas.Children.Add(trail);

                    double trailWidth = enemy.Size * (isDashing ? 1.0 : 0.5);
                    double trailHeight = isDashing ? 9 : 5;

                    AbsoluteLayout.SetLayoutBounds(
                        trail,
                        new Rect(
                            enemy.X - trailWidth / 2,
                            enemy.Y + enemy.Size * 0.35,
                            trailWidth,
                            trailHeight));

                    await trail.FadeTo(0, 250);
                    GameCanvas.Children.Remove(trail);

                    await Task.Delay(60);
                }
            }
            catch (Exception)
            {
                // Ignore animation errors.
            }
        }

        private async Task CreateExplosion(double x, double y, double enemySize)
        {
            const int particleCount = 10;
            var random = new Random();

            var animations = new List<Task>();

            for (int i = 0; i < particleCount; i++)
            {
                double angle = 2 * Math.PI * i / particleCount;
                double distance = enemySize * (0.8 + random.NextDouble());

                double endX = x + Math.Cos(angle) * distance;
                double endY = y + Math.Sin(angle) * distance;

                var particle = new BoxView
                {
                    Color = i % 2 == 0 ? Colors.Orange : Colors.Yellow,
                    WidthRequest = 6,
                    HeightRequest = 6,
                    CornerRadius = 3,
                    InputTransparent = true,
                    ZIndex = 100
                };

                GameCanvas.Children.Add(particle);

                AbsoluteLayout.SetLayoutBounds(
                    particle,
                    new Rect(x - 3, y - 3, 6, 6));

                animations.Add(AnimateExplosionParticle(
                    particle, endX - x, endY - y));
            }

            await Task.WhenAll(animations);
        }

        private async Task AnimateExplosionParticle(
            View particle, double deltaX, double deltaY)
        {
            try
            {
                await Task.WhenAll(
                    particle.TranslateTo(deltaX, deltaY, 350, Easing.CubicOut),
                    particle.FadeTo(0, 350, Easing.CubicIn),
                    particle.ScaleTo(0.2, 350, Easing.CubicIn)
                );
            }
            finally
            {
                GameCanvas.Children.Remove(particle);
            }
        }

        private async Task AnimatePlayerDamage()
        {
            if (player == null)
                return;

            for (int i = 0; i < 6; i++)
            {
                if (player == null || !isGameRunning)
                    return;

                player.Visual.Opacity = 0.2;
                await Task.Delay(125);

                if (player == null || !isGameRunning)
                    return;

                player.Visual.Opacity = 1.0;
                await Task.Delay(125);
            }

            if (player != null)
                player.Visual.Opacity = 1.0;
        }

        private void LoseLife()
        {
            lives--;
            UpdateUI();

            if (lives <= 0)
            {
                EndGame();
            }
        }

        private void EndGame()
        {
            isGameRunning = false;
            isGamePaused = false;
            PauseButton.IsVisible = false;
            PauseButton.Text = "PAUSE";
            gameTimer?.Stop();
            enemySpawnTimer?.Stop();
            powerUpSpawnTimer?.Stop();

            GameOverHighScoreLabel.Text = $"High Score: {highScore}";

            GameOverOverlay.IsVisible = true;
            StartButton.IsEnabled = true;
        }

        private void UpdateDifficulty()
        {
            if (enemySpawnTimer == null)
                return;

            if (score >= 100)
            {
                enemySpawnTimer.Interval = TimeSpan.FromSeconds(1);
            }
            else if (score >= 50)
            {
                enemySpawnTimer.Interval = TimeSpan.FromSeconds(1.5);
            }
            else
            {
                enemySpawnTimer.Interval = TimeSpan.FromSeconds(2);
            }
        }

        private void UpdateWeapon()
        {
            if (DateTime.Now < tripleShotUntil)
            {
                currentWeapon = WeaponType.Triple;
                return;
            }

            if (score >= 150)
            {
                currentWeapon = WeaponType.Triple;
            }
            else if (score >= 50)
            {
                currentWeapon = WeaponType.Double;
            }
            else
            {
                currentWeapon = WeaponType.Single;
            }
        }

        private string GetWeaponName()
        {
            return currentWeapon switch
            {
                WeaponType.Single => "Weapon: Single",
                WeaponType.Double => "Weapon: Double",
                WeaponType.Triple => "Weapon: Triple",
                _ => "Weapon: Single"
            };
        }

        private void UpdateWeaponLabel()
        {
            if (tripleShotUntil != DateTime.MinValue &&
                DateTime.Now < tripleShotUntil)
            {
                int secondsRemaining = (int)Math.Ceiling(
                    (tripleShotUntil - DateTime.Now).TotalSeconds);

                WeaponLabel.Text = $"Triple Shot: {secondsRemaining}s";
            }
            else
            {
                WeaponLabel.Text = GetWeaponName();
            }

            WeaponLabel.TextColor = currentWeapon switch
            {
                WeaponType.Single => Colors.White,
                WeaponType.Double => Colors.Gold,
                WeaponType.Triple => Colors.OrangeRed,
                _ => Colors.White
            };
        }

        private async Task ShowPowerUpMessage(
            string text,
            double x,
            double y,
            Color color)
        {
            var message = new Label
            {
                Text = text,
                TextColor = color,
                FontSize = 22,
                FontAttributes = FontAttributes.Bold,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                BackgroundColor = Color.FromArgb("#CC000000"),
                WidthRequest = 220,
                HeightRequest = 55,
                Opacity = 0,
                ZIndex = 1000,
                InputTransparent = true
            };

            double left = Math.Clamp(
                x - 110,
                0,
                Math.Max(0, canvasWidth - 220));

            double top = Math.Clamp(
                y - 27,
                0,
                Math.Max(0, canvasHeight - 55));

            AbsoluteLayout.SetLayoutBounds(
                message,
                new Rect(left, top, 220, 55));

            GameCanvas.Children.Add(message);

            try
            {
                await message.FadeTo(1, 200);
                await Task.Delay(700);
                await message.TranslateTo(0, -25, 400, Easing.CubicOut);
                await message.FadeTo(0, 350);
            }
            finally
            {
                GameCanvas.Children.Remove(message);
            }
        }

        private void UpdateTripleShotCountdown()
        {
            if (tripleShotUntil == DateTime.MinValue)
                return;

            int secondsRemaining = (int)Math.Ceiling(
                (tripleShotUntil - DateTime.Now).TotalSeconds);

            if (secondsRemaining != lastDisplayedTripleSeconds)
            {
                lastDisplayedTripleSeconds = secondsRemaining;
                UpdateWeaponLabel();
            }
        }

        private void UpdateShieldVisual()
        {
            bool shieldActive =
                shieldUntil != DateTime.MinValue &&
                DateTime.Now < shieldUntil;

            if (!shieldActive)
            {
                if (shieldVisual != null)
                {
                    GameCanvas.Children.Remove(shieldVisual);
                    shieldVisual = null;
                }

                return;
            }

            if (player == null)
                return;

            if (shieldVisual == null)
            {
                shieldVisual = new Microsoft.Maui.Controls.Shapes.Ellipse
                {
                    Stroke = new SolidColorBrush(Colors.DeepSkyBlue),
                    StrokeThickness = 3,
                    Fill = new SolidColorBrush(Colors.Transparent),
                    InputTransparent = true
                };

                GameCanvas.Children.Add(shieldVisual);
            }

            // Create a pulsing shield effect
            double pulse = (Math.Sin(
                DateTime.Now.TimeOfDay.TotalSeconds * 5) + 1) / 2;

            double diameter = player.Size + 16 + pulse * 8;

            shieldVisual.StrokeThickness = 2 + pulse * 2;

            AbsoluteLayout.SetLayoutBounds(
                shieldVisual,
                new Rect(
                    player.X - diameter / 2,
                    player.Y - diameter / 2,
                    diameter,
                    diameter));
        }

        private void UpdateUI()
        {
            ScoreLabel.Text = $"Score : {score}";
            LivesLabel.Text = $"Lives: {lives}";
            UpdateWeaponLabel();
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            gameTimer?.Stop();
            enemySpawnTimer?.Stop();
            powerUpSpawnTimer?.Stop();
        }

        private void OnPowerUpSpawn(object sender, EventArgs e)
        {
            if (!isGameRunning)
                return;

            SpawnPowerUp();
        }

        private void OnPauseClicked(object sender, EventArgs e)
        {
            if (!isGameRunning)
                return;

            isGamePaused = !isGamePaused;

            if (isGamePaused)
            {
                PauseMenuOverlay.Opacity = 0;
                PauseMenuOverlay.Scale = 0.9;
                PauseMenuOverlay.IsVisible = true;
                _ = Task.WhenAll(
                    PauseMenuOverlay.FadeTo(1, 250),
                    PauseMenuOverlay.ScaleTo(1, 250));
            }
            else
            {
                PauseMenuOverlay.IsVisible = false;
            }

            if (isGamePaused)
            {
                PauseMenuScoreLabel.Text = $"Score: {score}";
            }

            PauseButton.Text = isGamePaused ? "RESUME" : "PAUSE";

            if (isGamePaused)
            {
                // Save remaining Triple Shot time
                pausedTripleShotSeconds = tripleShotUntil == DateTime.MinValue
                    ? 0
                    : Math.Max(0, (tripleShotUntil - DateTime.Now).TotalSeconds);

                // Save remaining Shield time
                pausedShieldSeconds = shieldUntil == DateTime.MinValue
                    ? 0
                    : Math.Max(0, (shieldUntil - DateTime.Now).TotalSeconds);

                gameTimer?.Stop();
                enemySpawnTimer?.Stop();
                powerUpSpawnTimer?.Stop();
            }
            else
            {
                // Restore remaining Triple Shot time
                if (pausedTripleShotSeconds > 0)
                {
                    tripleShotUntil = DateTime.Now.AddSeconds(pausedTripleShotSeconds);
                }
                else
                {
                    tripleShotUntil = DateTime.MinValue;
                }

                // Restore remaining Shield time
                if (pausedShieldSeconds > 0)
                {
                    shieldUntil = DateTime.Now.AddSeconds(pausedShieldSeconds);
                }
                else
                {
                    shieldUntil = DateTime.MinValue;
                }

                lastDisplayedTripleSeconds = -1;
                UpdateWeapon();
                UpdateUI();

                gameTimer?.Start();
                enemySpawnTimer?.Start();
                powerUpSpawnTimer?.Start();
            }
        }

        private void OnRestartClicked(object sender, EventArgs e)
        {
            isGameRunning = false;
            isGamePaused = false;

            gameTimer?.Stop();
            enemySpawnTimer?.Stop();
            powerUpSpawnTimer?.Stop();

            PauseMenuOverlay.IsVisible = false;
            PauseButton.Text = "PAUSE";

            StartGame();
        }

        private void OnMainMenuClicked(object sender, EventArgs e)
        {
            isGameRunning = false;
            isGamePaused = false;

            gameTimer?.Stop();
            enemySpawnTimer?.Stop();
            powerUpSpawnTimer?.Stop();

            enemies.Clear();
            bullets.Clear();
            powerUps.Clear();
            enemyHealthBars.Clear();

            GameCanvas.Children.Clear();
            shieldVisual = null;

            PauseMenuOverlay.IsVisible = false;
            GameOverOverlay.IsVisible = false;

            PauseButton.IsVisible = false;
            PauseButton.Text = "PAUSE";

            StartButton.IsEnabled = true;

            score = 0;
            lives = 3;
            currentWeapon = WeaponType.Single;

            tripleShotUntil = DateTime.MinValue;
            shieldUntil = DateTime.MinValue;
            playerInvulnerableUntil = DateTime.MinValue;

            UpdateUI();
        }

        private void SpawnPowerUp()
        {
            if (powerUps.Count >= 1)
                return;

            if (canvasWidth <= 40 || canvasHeight <= 40)
                return;

            Random rand = new Random();

            double x = 20 + rand.NextDouble() * (canvasWidth - 40);
            double y = 20 + rand.NextDouble() * (canvasHeight - 40);

            var availableTypes = new List<PowerUpType>
            {
                PowerUpType.TripleShot,
                PowerUpType.Shield
            };

            if (lives < MaxLives)
            {
                availableTypes.Add(PowerUpType.ExtraLife);
            }

            PowerUpType type =
                availableTypes[rand.Next(availableTypes.Count)];

            PowerUp powerUp = new PowerUp(x, y, type);

            powerUps.Add(powerUp);
            GameCanvas.Children.Add(powerUp.Visual);

            AbsoluteLayout.SetLayoutBounds(
                powerUp.Visual,
                new Rect(
                    powerUp.X - powerUp.Size / 2,
                    powerUp.Y - powerUp.Size / 2,
                    powerUp.Size,
                    powerUp.Size));
        }

    }
}
