using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SoundCloudClient
{
    public partial class HsvColorPicker : UserControl
    {
        // ═══ SelectedColor DP ═══
        public static readonly DependencyProperty SelectedColorProperty =
            DependencyProperty.Register(nameof(SelectedColor), typeof(Color), typeof(HsvColorPicker),
                new FrameworkPropertyMetadata(Colors.Orange, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorChanged));

        public Color SelectedColor
        {
            get => (Color)GetValue(SelectedColorProperty);
            set => SetValue(SelectedColorProperty, value);
        }

        // ═══ SelectedColorChanged event ═══
        public static readonly RoutedEvent SelectedColorChangedEvent =
            EventManager.RegisterRoutedEvent(nameof(SelectedColorChanged), RoutingStrategy.Bubble,
                typeof(RoutedPropertyChangedEventHandler<Color>), typeof(HsvColorPicker));

        public event RoutedPropertyChangedEventHandler<Color> SelectedColorChanged
        {
            add => AddHandler(SelectedColorChangedEvent, value);
            remove => RemoveHandler(SelectedColorChangedEvent, value);
        }

        private void RaiseSelectedColorChanged(Color oldColor, Color newColor)
        {
            var args = new RoutedPropertyChangedEventArgs<Color>(oldColor, newColor, SelectedColorChangedEvent);
            RaiseEvent(args);
        }

        // ═══ Internal HSV state ═══
        private double _hue = 30;    // 0-360
        private double _sat = 1.0;   // 0-1
        private double _val = 1.0;   // 0-1
        private bool _updating = false;

        public HsvColorPicker()
        {
            InitializeComponent();

            SvCanvas.MouseDown += SvCanvas_MouseDown;
            SvCanvas.MouseMove += SvCanvas_MouseMove;
            SvCanvas.MouseUp += SvCanvas_MouseUp;

            HueCanvas.MouseDown += HueCanvas_MouseDown;
            HueCanvas.MouseMove += HueCanvas_MouseMove;
            HueCanvas.MouseUp += HueCanvas_MouseUp;

            Loaded += (_, __) => UpdateVisuals(); // update cursor/marker positions without raising event
        }

        // ═══ SV square interaction ═══
        private bool _draggingSv = false;

        private void SvCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _draggingSv = true;
            Mouse.Capture(SvCanvas);
            UpdateSvFromMouse(e.GetPosition(SvCanvas));
        }

        private void SvCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_draggingSv) UpdateSvFromMouse(e.GetPosition(SvCanvas));
        }

        private void SvCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _draggingSv = false;
            Mouse.Capture(null);
        }

        private void UpdateSvFromMouse(Point p)
        {
            _sat = Math.Clamp(p.X / 180.0, 0, 1);
            _val = Math.Clamp(1.0 - p.Y / 180.0, 0, 1);
            UpdateFromHsv();
        }

        // ═══ Hue slider interaction ═══
        private bool _draggingHue = false;

        private void HueCanvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _draggingHue = true;
            Mouse.Capture(HueCanvas);
            UpdateHueFromMouse(e.GetPosition(HueCanvas));
        }

        private void HueCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_draggingHue) UpdateHueFromMouse(e.GetPosition(HueCanvas));
        }

        private void HueCanvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            _draggingHue = false;
            Mouse.Capture(null);
        }

        private void UpdateHueFromMouse(Point p)
        {
            _hue = Math.Clamp(p.Y / 180.0 * 360.0, 0, 360);
            UpdateFromHsv();
        }

        // ═══ Update visuals only (no event) ═══
        private void UpdateVisuals()
        {
            _updating = true;
            var pureColor = HsvToRgb(_hue, 1.0, 1.0);
            HueFill.Color = pureColor;
            var cx = _sat * 180 - 8;
            var cy = (1.0 - _val) * 180 - 8;
            SvCursor.SetValue(Canvas.LeftProperty, cx);
            SvCursor.SetValue(Canvas.TopProperty, cy);
            SvCursorShadow.SetValue(Canvas.LeftProperty, cx + 1);
            SvCursorShadow.SetValue(Canvas.TopProperty, cy + 1);
            var hy = (_hue / 360.0) * 180 - 4;
            HueMarker.SetValue(Canvas.TopProperty, hy);
            _updating = false;
        }

        // ═══ Update everything from HSV ═══
        private void UpdateFromHsv()
        {
            _updating = true;

            // Update hue rect fill
            var pureColor = HsvToRgb(_hue, 1.0, 1.0);
            HueFill.Color = pureColor;

            // Update SV cursor position
            var cx = _sat * 180 - 8;
            var cy = (1.0 - _val) * 180 - 8;
            SvCursor.SetValue(Canvas.LeftProperty, cx);
            SvCursor.SetValue(Canvas.TopProperty, cy);
            SvCursorShadow.SetValue(Canvas.LeftProperty, cx + 1);
            SvCursorShadow.SetValue(Canvas.TopProperty, cy + 1);

            // Update hue marker position
            var hy = (_hue / 360.0) * 180 - 4;
            HueMarker.SetValue(Canvas.TopProperty, hy);

            // Update SelectedColor + raise event
            var oldColor = SelectedColor;
            var result = HsvToRgb(_hue, _sat, _val);
            SelectedColor = result;
            RaiseSelectedColorChanged(oldColor, result);

            _updating = false;
        }

        // ═══ When SelectedColor is set externally ═══
        private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var picker = (HsvColorPicker)d;
            if (picker._updating) return;
            var c = (Color)e.NewValue;
            RgbToHsv(c, out picker._hue, out picker._sat, out picker._val);
            picker.UpdateFromHsv();
        }

        // ═══ HSV → RGB ═══
        private static Color HsvToRgb(double h, double s, double v)
        {
            h = h % 360;
            if (h < 0) h += 360;

            var c = v * s;
            var x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            var m = v - c;

            double r1, g1, b1;
            if (h < 60)       { r1 = c; g1 = x; b1 = 0; }
            else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
            else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
            else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
            else              { r1 = c; g1 = 0; b1 = x; }

            return Color.FromRgb(
                (byte)Math.Round((r1 + m) * 255),
                (byte)Math.Round((g1 + m) * 255),
                (byte)Math.Round((b1 + m) * 255));
        }

        // ═══ RGB → HSV ═══
        private static void RgbToHsv(Color color, out double h, out double s, out double v)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;

            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var d = max - min;

            // Hue
            if (d == 0) h = 0;
            else if (max == r) h = 60 * (((g - b) / d) % 6);
            else if (max == g) h = 60 * (((b - r) / d) + 2);
            else h = 60 * (((r - g) / d) + 4);

            if (h < 0) h += 360;

            // Saturation
            s = max == 0 ? 0 : d / max;

            // Value
            v = max;
        }
    }
}
