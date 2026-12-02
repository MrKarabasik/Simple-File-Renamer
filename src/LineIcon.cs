using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace SimpleFileRenamer;

public sealed class LineIcon : TemplatedControl
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));
    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }

    static LineIcon() => AffectsRender<LineIcon>(DataProperty, ForegroundProperty);

    public LineIcon() { Width = 17; Height = 17; IsHitTestVisible = false; }

    public override void Render(DrawingContext context)
    {
        if (Data is null) return;
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
            context.DrawGeometry(null, new Pen(Foreground, 1.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Data);
    }
}
