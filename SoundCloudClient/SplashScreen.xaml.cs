using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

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
            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
            var easeInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };
            var bounceOut = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 };

            // ═══ Фаза 1: Частицы появляются (0 — 0.8s) ═══
            var particles = new[] { Particle1, Particle2, Particle3, Particle4, Particle5, Particle6 };
            for (int i = 0; i < particles.Length; i++)
            {
                var delay = TimeSpan.FromSeconds(0.1 + i * 0.12);
                var p = particles[i];

                // Появление
                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
                {
                    BeginTime = delay,
                    EasingFunction = easeOut
                };
                p.BeginAnimation(OpacityProperty, fadeIn);

                // Плавное парение вверх-вниз (бесконечное)
                var floatY = new DoubleAnimationUsingKeyFrames
                {
                    BeginTime = delay,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                floatY.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))));
                floatY.KeyFrames.Add(new EasingDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5 + i * 0.2))));
                floatY.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3 + i * 0.2))));
                p.BeginAnimation(Canvas.TopProperty, floatY);
            }

            // ═══ Фаза 2: Диск появляется с масштабированием (0.3 — 1.0s) ═══
            var discFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(0.3),
                EasingFunction = easeOut
            };
            DiscGroup.BeginAnimation(OpacityProperty, discFadeIn);

            var discScaleIn = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(0.3)
            };
            discScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(0.6, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))));
            discScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(1.08, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.4))) { EasingFunction = easeOut });
            discScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(0.97, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.55))) { EasingFunction = easeInOut });
            discScaleIn.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.65))) { EasingFunction = easeOut });
            DiscScale.BeginAnimation(ScaleTransform.ScaleXProperty, discScaleIn);
            DiscScale.BeginAnimation(ScaleTransform.ScaleYProperty, discScaleIn);

            // ═══ Фаза 3: Пульсирующее свечение (0.8s — бесконечно) ═══
            var glowFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.6))
            {
                BeginTime = TimeSpan.FromSeconds(0.8),
                EasingFunction = easeOut
            };
            OuterGlow.BeginAnimation(OpacityProperty, glowFadeIn);

            var glow2FadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.6))
            {
                BeginTime = TimeSpan.FromSeconds(0.9),
                EasingFunction = easeOut
            };
            OuterGlow2.BeginAnimation(OpacityProperty, glow2FadeIn);

            // Пульсация свечения
            var glowPulse = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(1.2),
                RepeatBehavior = RepeatBehavior.Forever
            };
            glowPulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))));
            glowPulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.12, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.8))) { EasingFunction = easeInOut });
            glowPulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.6))) { EasingFunction = easeInOut });
            GlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, glowPulse);
            GlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, glowPulse);

            var glow2Pulse = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(1.4),
                RepeatBehavior = RepeatBehavior.Forever
            };
            glow2Pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))));
            glow2Pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.0))) { EasingFunction = easeInOut });
            glow2Pulse.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.0))) { EasingFunction = easeInOut });
            GlowScale2.BeginAnimation(ScaleTransform.ScaleXProperty, glow2Pulse);
            GlowScale2.BeginAnimation(ScaleTransform.ScaleYProperty, glow2Pulse);

            // ═══ Фаза 4: Вращение бликов на диске (1.0s — бесконечно) ═══
            var discSpin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(2.5))
            {
                BeginTime = TimeSpan.FromSeconds(1.0),
                RepeatBehavior = RepeatBehavior.Forever
            };
            HighlightRotate.BeginAnimation(RotateTransform.AngleProperty, discSpin);

            var discSpin2 = new DoubleAnimation(180, 540, TimeSpan.FromSeconds(4))
            {
                BeginTime = TimeSpan.FromSeconds(1.2),
                RepeatBehavior = RepeatBehavior.Forever
            };
            HighlightRotate2.BeginAnimation(RotateTransform.AngleProperty, discSpin2);

            // ═══ Фаза 5: Текст и прогресс (0.9 — 1.5s) ═══
            var nameFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(0.9),
                EasingFunction = easeOut
            };
            AppNameGroup.BeginAnimation(OpacityProperty, nameFadeIn);

            // Название поднимается снизу
            var nameSlideIn = new DoubleAnimation(12, 0, TimeSpan.FromSeconds(0.5))
            {
                BeginTime = TimeSpan.FromSeconds(0.9),
                EasingFunction = easeOut
            };
            AppNameGroup.RenderTransform = new TranslateTransform();
            ((TranslateTransform)AppNameGroup.RenderTransform).BeginAnimation(TranslateTransform.YProperty, nameSlideIn);

            var statusFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.4))
            {
                BeginTime = TimeSpan.FromSeconds(1.1),
                EasingFunction = easeOut
            };
            StatusText.BeginAnimation(OpacityProperty, statusFadeIn);

            var progressFadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.4))
            {
                BeginTime = TimeSpan.FromSeconds(1.2),
                EasingFunction = easeOut
            };
            ProgressGroup.BeginAnimation(OpacityProperty, progressFadeIn);

            // ═══ Прогресс-бар ═══
            AnimateProgress();

            // Статус
            AnimateStatus();
        }

        private void AnimateProgress()
        {
            // Анимация ширины ProgressIndicator (0 → 220)
            var progress = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = TimeSpan.FromSeconds(1.2)
            };
            progress.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0))));
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(44, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.5))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            progress.KeyFrames.Add(new LinearDoubleKeyFrame(88, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.2))));
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(132, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.0))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            progress.KeyFrames.Add(new LinearDoubleKeyFrame(176, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.6))));
            progress.KeyFrames.Add(new EasingDoubleKeyFrame(220, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.2))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

            ProgressIndicator.BeginAnimation(FrameworkElement.WidthProperty, progress);
        }

        private void AnimateStatus()
        {
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(0.55)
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

                // Плавная смена текста
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.12));
                fadeOut.Completed += (_, _) =>
                {
                    if (currentStep < statuses.Length)
                    {
                        StatusText.Text = statuses[currentStep];
                        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.15));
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

            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.35))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, fadeOut);
        }

        public void SetStatus(string text)
        {
            StatusText.Text = text;
        }

        public void SetProgress(double value)
        {
            var width = Math.Clamp(value / 100.0 * 220, 0, 220);
            ProgressIndicator.Width = width;
        }
    }
}
