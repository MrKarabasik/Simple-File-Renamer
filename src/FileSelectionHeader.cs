using System.Runtime.InteropServices;

namespace SimpleFileRenamer;

// A real checkbox keeps keyboard navigation and the accessible three-state value available.
internal sealed class FileSelectionHeader : CheckBox
{
    private readonly PhotoFileList list;

    internal FileSelectionHeader(PhotoFileList list)
    {
        this.list = list;
        Name = "fileSelectionHeader";
        AutoCheck = false;
        ThreeState = true;
        CheckAlign = ContentAlignment.MiddleCenter;
        BackColor = list.BackColor;
        Visible = false;
        list.DrawColumnHeader += DrawHeader;
    }

    private int CheckWidth => LogicalToDeviceUnits(20);

    internal void UpdatePosition()
    {
        if (Parent is null || list.View != View.Details || !list.IsHandleCreated || list.Columns.Count == 0)
        {
            Visible = false;
            return;
        }

        if (!GetWindowRect(list.HeaderHandle, out var rect)) { Visible = false; return; }
        Point origin = Parent.PointToClient(new Point(rect.Left, rect.Top));
        int width = CheckWidth;
        // Leave the native divider available for resizing, even when the first column is very narrow.
        Visible = origin.X >= 0 && list.Columns[0].Width >= width + LogicalToDeviceUnits(4);
        if (Visible) Bounds = new Rectangle(origin.X, origin.Y + 1, width, Math.Max(1, rect.Bottom - rect.Top - 2));
    }

    private void DrawHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        UpdatePosition();
        if (e.ColumnIndex != 0 || !Visible) { e.DrawDefault = true; return; }

        e.DrawBackground();
        Rectangle label = e.Bounds;
        int inset = CheckWidth + LogicalToDeviceUnits(3);
        label.X += inset;
        label.Width = Math.Max(0, label.Width - inset - 2);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text, e.Font, label, list.ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);
}
