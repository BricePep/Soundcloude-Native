using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace SoundCloudClient
{
    public partial class SplashScreen : Window
    {
        private bool _isClosing = false;

        public SplashScreen()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            StartAnimation();
        }

        private void StartAnimation()
        {
            var easeOut = new QuinticEase { EasingMode = EasingMode.EaseOut };
            var easeInOut = new QuinticEase { EasingMode = EasingMode.EaseInOut };
            var softBounce = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 8 };

            // === Phase 0: Window fades in + scales from 0.92 -> 1.0 (smooth, no overshoot) ===
            var rootFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.6))
            {
                EasingFunction = easeOut
            };
            RootBorder.BeginAnimation(OpacityProperty, rootFadeIn);

            var rootScaleIn = new DoubleAnimationUsingKeyFrames();
            rootScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            rootScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.7))) { EasingFunction = easeOut });
            RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, rootScaleIn);
            RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, rootScaleIn);

            // === Phase 1: Ambient glow breathes in ===
            var ambientIn = new DoubleAnimation(0, 0.7, TimeSpan.FromSeconds(1.2))
            {
                BeginTime = TimeSpan.FromSeconds(0.3),
                EasingFunction = easeOut
            };
            AmbientGlow.BeginAnimation(OpacityProperty, ambientIn);

            var ambientPulse = new DoubleAnimation(0.7, 0.4, TimeSpan.FromSeconds(2.5))
            {
                BeginTime = TimeSpan.FromSeconds(1.5),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = easeInOut
            };
            AmbientGlow.BeginAnimation(OpacityProperty, ambientIn);
            ambientPulse.BeginTime = TimeSpan.FromSeconds(1.5);
            AmbientGlow.BeginAnimation(OpacityProperty, ambientIn);

            // Schedule ambient pulse after initial fade
            var ambientTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            ambientTimer.Tick += (s, ev) =>
            {
                ambientTimer.Stop();
                var pulse = new DoubleAnimation(0.7, 0.35, TimeSpan.FromSeconds(2.2))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = easeInOut
                };
                AmbientGlow.BeginAnimation(OpacityProperty, pulse);
            };
            ambientTimer.Start();

            // === Phase 2: Particles drift in with staggered timing ===
            var particles = new[] { Particle1, Particle2, Particle3, Particle4, Particle5, Particle6, Particle7, Particle8, Particle9, Particle10, Particle11, Particle12 };
            var rng = new Random(42);
            for (int i = 0; i < particles.Length; i++)
            {
                var delay = TimeSpan.FromSeconds(0.2 + i * 0.08);
                var p = particles[i];

                var fadeIn = new DoubleAnimation(0, 0.6 + rng.NextDouble() * 0.4, TimeSpan.FromSeconds(0.8 + rng.NextDouble() * 0.4))
                {
                    BeginTime = delay,
                    EasingFunction = easeOut
                };
                p.BeginAnimation(OpacityProperty, fadeIn);

                double floatRange = 8 + rng.NextDouble() * 12;
                double floatDuration = 2.5 + rng.NextDouble() * 2.0;
                var floatY = new DoubleAnimation(0, -floatRange, TimeSpan.FromSeconds(floatDuration))
                {
                    BeginTime = delay,
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = easeInOut
                };
                p.BeginAnimation(Canvas.TopProperty, floatY);

                double driftX = (rng.NextDouble() - 0.5) * 6;
                var floatX = new DoubleAnimation(0, driftX, TimeSpan.FromSeconds(floatDuration * 1.3))
                {
                    BeginTime = delay,
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = easeInOut
                };
                p.BeginAnimation(Canvas.LeftProperty, floatX);
            }

            // === Phase 3: Disc appears with elastic scale ===
            var discFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.7))
            {
                BeginTime = TimeSpan.FromSeconds(0.3),
                EasingFunction = easeOut
            };
            DiscGroup.BeginAnimation(OpacityProperty, discFadeIn);

            var discScaleIn = new DoubleAnimation(0.4, 1.0, TimeSpan.FromSeconds(1.0))
            {
                BeginTime = TimeSpan.FromSeconds(0.3),
                EasingFunction = softBounce
            };
            DiscScale.BeginAnimation(ScaleTransform.ScaleXProperty, discScaleIn);
            DiscScale.BeginAnimation(ScaleTransform.ScaleYProperty, discScaleIn);

            // Disc slow continuous rotation
            var discSpin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(8))
            {
                BeginTime = TimeSpan.FromSeconds(0.5),
                RepeatBehavior = RepeatBehavior.Forever
            };
            DiscRotate.BeginAnimation(RotateTransform.AngleProperty, discSpin);

            // Highlight spins
            var hlSpin1 = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(3))
            {
                BeginTime = TimeSpan.FromSeconds(0.8),
                RepeatBehavior = RepeatBehavior.Forever
            };
            HighlightRotate.BeginAnimation(RotateTransform.AngleProperty, hlSpin1);

            var hlSpin2 = new DoubleAnimation(120, 480, TimeSpan.FromSeconds(5))
            {
                BeginTime = TimeSpan.FromSeconds(1.0),
                RepeatBehavior = RepeatBehavior.Forever
            };
            HighlightRotate2.BeginAnimation(RotateTransform.AngleProperty, hlSpin2);

            // === Phase 4: Soundwave rings pulse outward ===
            AnimateRing(Ring1, Ring1Scale, 1.0, 0.0);
            AnimateRing(Ring2, Ring2Scale, 1.8, 0.15);
            AnimateRing(Ring3, Ring3Scale, 2.6, 0.3);

            // === Phase 5: Text slides up with stagger ===
            var nameFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.6))
            {
                BeginTime = TimeSpan.FromSeconds(0.9),
                EasingFunction = easeOut
            };
            AppNameGroup.BeginAnimation(OpacityProperty, nameFadeIn);

            var nameSlideIn = new DoubleAnimation(20, 0, TimeSpan.FromSeconds(0.7))
            {
                BeginTime = TimeSpan.FromSeconds(0.9),
                EasingFunction = easeOut
            };
            AppNameSlide.BeginAnimation(TranslateTransform.YProperty, nameSlideIn);

            // "NATIVE" text fades in separately (stagger effect)
            var nativeFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(1.2),
                EasingFunction = easeOut
            };
            NativeText.BeginAnimation(OpacityProperty, nativeFadeIn);

            var statusFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(1.3),
                EasingFunction = easeOut
            };
            StatusText.BeginAnimation(OpacityProperty, statusFadeIn);

            var progressFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(1.4),
                EasingFunction = easeOut
            };
            ProgressGroup.BeginAnimation(OpacityProperty, progressFadeIn);

            // === Progress bar ===
            AnimateProgress();
            AnimateShimmer();
            AnimateStatus();
        }

        private void AnimateRing(Ellipse ring, ScaleTransform scale, double startDelay, double extraDelay)
        {
            var easeOut = new QuinticEase { EasingMode = EasingMode.EaseOut };

            var ringAnim = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(startDelay),
                RepeatBehavior = RepeatBehavior.Forever
            };
            ringAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            ringAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.8, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.4))) { EasingFunction = easeOut });
            ringAnim.KeyFrames.Add(new EasingDoubleKeyFrame(1.8, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.4))));

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, ringAnim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, ringAnim);

            var ringOpacity = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(startDelay),
                RepeatBehavior = RepeatBehavior.Forever
            };
            ringOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(0.6, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            ringOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.4))) { EasingFunction = easeOut });
            ringOpacity.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.4))));

            ring.BeginAnimation(OpacityProperty, ringOpacity);
        }

        private void AnimateProgress()
        {
            var easeOut = new QuinticEase { EasingMode = EasingMode.EaseOut };
            var easeInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };

            var progress = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(1.4)
            };
            progress.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(65, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.6))) { EasingFunction = easeOut });
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(104, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.2))) { EasingFunction = easeInOut });
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(156, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.8))) { EasingFunction = easeInOut });
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(208, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.4))) { EasingFunction = easeInOut });
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(260, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.0))) { EasingFunction = easeOut });

            ProgressIndicator.BeginAnimation(FrameworkElement.WidthProperty, progress);
        }

        private void AnimateShimmer()
        {
            var shimmer = new ThicknessAnimation(
                new Thickness(-60, 0, 0, 0),
                new Thickness(320, 0, 0, 0),
                TimeSpan.FromSeconds(1.8))
            {
                BeginTime = TimeSpan.FromSeconds(1.6),
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            ProgressShimmer.BeginAnimation(FrameworkElement.MarginProperty, shimmer);
        }

        private void AnimateStatus()
        {
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(0.6)
            };
            int step = 0;
            string[] statuses =
            {
                "Загрузка компонентов...",
                "Инициализация плеера...",
                "Подключение к SoundCloud...",
                "Загрузка библиотеки...",
                "Подготовка интерфейса...",
                "Готово"
            };

            timer.Tick += (s, e) =>
            {
                if (step >= statuses.Length)
                {
                    timer.Stop();
                    return;
                }

                int currentStep = step;
                step++;

                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.15))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                fadeOut.Completed += (_, _) =>
                {
                    if (currentStep < statuses.Length)
                    {
                        StatusText.Text = statuses[currentStep];
                        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.2))
                        {
                            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                        };
                        StatusText.BeginAnimation(OpacityProperty, fadeIn);
                    }
                };
                StatusText.BeginAnimation(OpacityProperty, fadeOut);
            };

            timer.Start();
            StatusText.Text = statuses[0];
        }

        public void FadeOut()
        {
            if (_isClosing) return;
            _isClosing = true;

            var easeIn = new QuinticEase { EasingMode = EasingMode.EaseIn };

            var scaleUp = new DoubleAnimation(1.0, 1.03, TimeSpan.FromSeconds(0.4))
            {
                EasingFunction = easeIn
            };
            RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleUp);
            RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleUp);

            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.4))
            {
                EasingFunction = easeIn
            };
            fadeOut.Completed += (s, e) => Close();
            RootBorder.BeginAnimation(OpacityProperty, fadeOut);
        }

        public void SetStatus(string text)
        {
            StatusText.Text = text;
        }

        public void SetProgress(double value)
        {
            var width = Math.Clamp(value / 100.0 * 260, 0, 260);
            ProgressIndicator.Width = width;
        }
    }
}
