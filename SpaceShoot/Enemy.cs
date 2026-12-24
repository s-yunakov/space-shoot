using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SpaceShoot
{
    public enum EnemyType
    {
        Normal,
        Fast,
        Armored
    }
    public class Enemy
    {
        public EnemyType Type { get; private set; }
        public double X { get; private set; }
        public double Y { get; private set; }
        public double Size { get; private set; } = 30;
        public Image Visual { get; private set; }
        public int Health { get; set; }
        public bool IsDashing => isDashing;
        public bool DashJustStarted { get; private set; }
        public bool DashJustEnded { get; private set; }
        public int MaxHealth { get; private set; }
        public int ScoreValue { get; private set; }

        private readonly string[] enemySprites =
        {
            "alien1.png",
            "alien2.png",
            "alien3.png",
            "monster.png",
            "ufo.png"
        };

        private double velocityX;
        private double velocityY;
        private double speed;
        private Random random = new Random();
        private DateTime lastDirectionChange;
        private int directionChangeInterval = 2000; // Change direction every 2 seconds
        private DateTime lastTargetUpdate;
        private const int TargetUpdateInterval = 500;
        private DateTime lastDashTime;
        private DateTime dashEndTime;
        private bool isDashing;

        private const int DashCooldown = 3500;
        private const int DashDuration = 350;
        private const double DashSpeedMultiplier = 2.0;


        public Enemy(double x, double y)
        {
            X = x;
            Y = y;

            Type = (EnemyType)random.Next(3);

            switch (Type)
            {
                case EnemyType.Normal:
                    Size = 30;
                    speed = 1.5 + random.NextDouble();
                    Health = 2;
                    MaxHealth = 2;
                    ScoreValue = 10;
                    break;

                case EnemyType.Fast:
                    Size = 24;
                    speed = 3.0 + random.NextDouble();
                    Health = 1;
                    MaxHealth = 1;
                    ScoreValue = 20;
                    break;

                case EnemyType.Armored:
                    Size = 38;
                    speed = 1.0 + random.NextDouble() * 0.5;
                    Health = 4;
                    MaxHealth = 4;
                    ScoreValue = 40;
                    break;
            }

            string sprite;

            switch (Type)
            {
                case EnemyType.Normal:
                    sprite = random.Next(2) == 0
                        ? "alien1.png"
                        : "alien2.png";
                    break;

                case EnemyType.Fast:
                    sprite = "alien3.png";
                    break;

                case EnemyType.Armored:
                    sprite = random.Next(2) == 0
                        ? "monster.png"
                        : "ufo.png";
                    break;

                default:
                    sprite = "alien1.png";
                    break;
            }

            Visual = new Image
            {
                Source = sprite,
                WidthRequest = Size,
                HeightRequest = Size,
                Aspect = Aspect.AspectFit
            };

            if (Type == EnemyType.Fast)
            {
                Visual.Opacity = 0.75;
            }

            ChangeDirection();

            lastDirectionChange = DateTime.Now;
            lastDashTime = DateTime.Now;
            lastTargetUpdate = DateTime.Now;
        }


        public void Update(double screenWidth, double screenHeight)
        {
            // Move in current direction
            X += velocityX;
            Y += velocityY;

            // Bounce off walls
            if (X < Size / 2 || X > screenWidth - Size / 2)
            {
                velocityX = -velocityX;
                X = Math.Clamp(X, Size / 2, screenWidth - Size / 2);
            }

            if (Y < Size / 2 || Y > screenHeight - Size / 2)
            {
                velocityY = -velocityY;
                Y = Math.Clamp(Y, Size / 2, screenHeight - Size / 2);
            }

            // Periodically change direction for more interesting movement
            if ((DateTime.Now - lastDirectionChange).TotalMilliseconds > directionChangeInterval)
            {
                ChangeDirection();
                lastDirectionChange = DateTime.Now;
            }
        }

        // Changes the enemy's direction to a new random direction.
        private void ChangeDirection()
        {
            // Generate random angle
            double angle = random.NextDouble() * 2 * Math.PI;

            // Convert to velocity components
            velocityX = Math.Cos(angle) * speed;
            velocityY = Math.Sin(angle) * speed;
        }

        // Alternative update method: Makes the enemy move towards a target (like the player).
        // Maybe different types of enemies could use this behaviour.
        // This is not currently used but demonstrates how to create homing enemies.
        public void MoveTowards(double targetX, double targetY)
        {
            double dx = targetX - X;
            double dy = targetY - Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);

            if (distance > 0)
            {
                velocityX = (dx / distance) * speed;
                velocityY = (dy / distance) * speed;
            }
        }

        public void UpdateChase(double targetX, double targetY)
        {
            if (Type != EnemyType.Fast)
                return;

            if ((DateTime.Now - lastTargetUpdate).TotalMilliseconds >= TargetUpdateInterval)
            {
                MoveTowards(targetX, targetY);
                lastTargetUpdate = DateTime.Now;
            }
        }

        public void UpdateDash()
        {
            if (Type != EnemyType.Fast)
                return;

            DashJustEnded = false;
            DashJustStarted = false;

            DateTime now = DateTime.Now;

            // End the dash and restore normal speed
            if (isDashing && now >= dashEndTime)
            {
                isDashing = false;
                DashJustEnded = true;

                double currentSpeed = Math.Sqrt(
                    velocityX * velocityX + velocityY * velocityY);

                if (currentSpeed > 0)
                {
                    velocityX = velocityX / currentSpeed * speed;
                    velocityY = velocityY / currentSpeed * speed;
                }
            }

            // Start a new dash after cooldown
            if (!isDashing &&
                (now - lastDashTime).TotalMilliseconds >= DashCooldown)
            {
                isDashing = true;
                DashJustStarted = true;

                lastDashTime = now;
                dashEndTime = now.AddMilliseconds(DashDuration);

                velocityX *= DashSpeedMultiplier;
                velocityY *= DashSpeedMultiplier;
            }
        }
    }
}
