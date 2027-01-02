// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SMT;

public partial class Main
{
    // The coordinates are the original 595 × 210 projection in tools/artwork/art.py.
    Grid OrbitScene()
    {
        var scene = new Grid { ClipToBounds = true, Background = Clear };
        scene.SizeChanged += (_, e) => scene.Clip = new RectangleGeometry(new Rect(e.NewSize), 15, 15);
        var plane = new Grid { Width = 595, Height = 210, Background = Clear };
        var viewport = new Viewbox { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right, Child = plane };
        scene.Children.Add(viewport);
        var name = day ? "day" : "night";
        void Layer(string part, Transform? offset = null)
        {
            plane.Children.Add(new Image { Source = Asset(name + "-" + part), Width = 595, Height = 210,
                RenderTransform = offset ?? Transform.Identity, IsHitTestVisible = false });
        }
        Layer("sky");
        var sphere = new TranslateTransform();
        var orbit = new TranslateTransform();
        var tilt = new RotateTransform(0, 400, 106);
        var spin = new TransformGroup();
        spin.Children.Add(tilt);
        spin.Children.Add(sphere);
        Layer("planet", spin);
        var highlight = new TranslateTransform();
        var light = new Border
        {
            Width = 128, Height = 94, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(294, 5, 0, 0),
            Background = new RadialGradientBrush(Color.FromArgb(175,255,245,195), Color.FromArgb(0,255,207,145)),
            RenderTransform = highlight, Opacity = 0, IsHitTestVisible = false
        };
        plane.Children.Add(light);
        Layer("orbit", orbit);
        void Aim(Point? hit, bool instant = false)
        {
            var v = hit.HasValue ? hit.Value - new Point(400, 106) : new Vector();
            double strength = hit.HasValue ? Math.Clamp((206 - v.Length) / 72, 0, 1) : 0;
            double x = Math.Clamp(v.X / 95, -1, 1) * strength;
            double y = Math.Clamp(v.Y / 86, -1, 1) * strength;
            void Move(IAnimatable item, DependencyProperty property, double value, int duration)
            {
                var obj = (DependencyObject)item;
                double before = (double)obj.GetValue(property);
                obj.SetValue(property, value);
                item.BeginAnimation(property, instant ? null : Tween(before, value, hit.HasValue ? duration : 365));
            }
            Move(sphere, TranslateTransform.XProperty, x * 7, 175);
            Move(sphere, TranslateTransform.YProperty, y * 5, 175);
            Move(tilt, RotateTransform.AngleProperty, x * 5, 215);
            Move(orbit, TranslateTransform.XProperty, -x * 4, 235);
            Move(orbit, TranslateTransform.YProperty, -y * 3.5, 235);
            Move(highlight, TranslateTransform.XProperty, x * 28, 160);
            Move(highlight, TranslateTransform.YProperty, y * 17, 160);
            Move(light, OpacityProperty, strength, 210);
        }
        bool tracking = false;
        Point last = default;
        plane.MouseMove += (_, e) =>
        {
            if (!Animate)
            {
                if (tracking) Aim(null, true);
                tracking = false;
                return;
            }
            var cursor = e.GetPosition(plane);
            if ((cursor - new Point(400,106)).Length > 206)
            {
                if (tracking) Aim(null);
                tracking = false;
                return;
            }
            if (tracking && (last - cursor).LengthSquared < 4) return;
            last = cursor;
            tracking = true;
            Aim(cursor);
        };
        plane.MouseLeave += (_, _) =>
        {
            if (tracking) Aim(null, !Animate);
            tracking = false;
        };
#if SMT_SMOKE
        previewOrbit = Aim;
#endif
        return scene;
    }
#if SMT_SMOKE
    Action<Point?, bool>? previewOrbit;
#endif
}
