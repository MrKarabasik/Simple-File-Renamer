using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SimpleFileRenamer;

internal sealed class PhotoFileList : ListView
{
    // Two native image lists share slot numbers, so changing view keeps every ListViewItem.
    private const int CacheCapacity = 144;
    private readonly ImageList small = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new(36, 32) };
    private readonly ImageList large = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new(154, 104) };
    private readonly Dictionary<ListViewItem, long> cached = [];
    private readonly HashSet<ListViewItem> unavailable = [];
    private readonly HashSet<ListViewItem> queued = [];
    private readonly Queue<ListViewItem> pending = [];
    private long clock;
    private bool loading;
    internal event Action<ListViewItem>? PreviewRequested;

    internal PhotoFileList()
    {
        Dock = DockStyle.Fill;
        CheckBoxes = FullRowSelect = ShowItemToolTips = AutoArrange = true;
        HideSelection = UseCompatibleStateImageBehavior = false;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        BorderStyle = BorderStyle.FixedSingle;
        Alignment = ListViewAlignment.Top;
        DoubleBuffered = true;
        AccessibleName = "Файлы";
        // Keep native checkbox, text, focus and selection painting; request photos only for painted items.
        OwnerDraw = true;
        DrawColumnHeader += (_, e) => e.DrawDefault = true;
        DrawSubItem += (_, e) => e.DrawDefault = true;
        DrawItem += (_, e) => { e.DrawDefault = true; RequestImage(e.Item); };
        InitImages(small);
        InitImages(large);
        SmallImageList = small;
        LargeImageList = large;
        View = View.LargeIcon;
    }

    private static void InitImages(ImageList list)
    {
        _ = list.Handle; // ImageList now copies added bitmaps immediately.
        using var icon = new Bitmap(list.ImageSize.Width, list.ImageSize.Height);
        using var graphics = Graphics.FromImage(icon);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int h = Math.Min(40, icon.Height - 8), w = h * 3 / 4;
        int x = (icon.Width - w) / 2, y = (icon.Height - h) / 2;
        using var line = new Pen(SystemColors.GrayText, 1.5f);
        graphics.DrawPolygon(line, [new Point(x, y), new Point(x + w * 2 / 3, y), new Point(x + w, y + h / 4),
            new Point(x + w, y + h), new Point(x, y + h)]);
        graphics.DrawLine(line, x + w / 4, y + h / 2, x + w * 3 / 4, y + h / 2);
        graphics.DrawLine(line, x + w / 4, y + h * 2 / 3, x + w * 2 / 3, y + h * 2 / 3);
        list.Images.Add(icon);
    }

    private void RequestImage(ListViewItem item)
    {
        if (cached.ContainsKey(item)) { cached[item] = ++clock; return; }
        if (unavailable.Contains(item) || !queued.Add(item)) return;
        pending.Enqueue(item);
        if (loading) return;
        loading = true;
        BeginInvoke(LoadVisibleImages);
    }

    private async void LoadVisibleImages()
    {
        try
        {
            while (!IsDisposed && !Disposing && pending.TryDequeue(out var item))
            {
                if (item.ListView != this || !ClientRectangle.IntersectsWith(item.Bounds))
                { queued.Remove(item); continue; }
                string path = (string)item.Tag!;
                Size size = large.ImageSize;
                using var photo = await Task.Run(() => PhotoPreview.Read(path, size));
                queued.Remove(item);
                if (IsDisposed || Disposing) return;
                if (item.ListView != this) continue;
                if ((string)item.Tag! != path) { Invalidate(item.Bounds); continue; }
                if (photo is null) { unavailable.Add(item); continue; }
                if (!ClientRectangle.IntersectsWith(item.Bounds)) continue;
                int slot = small.Images.Count;
                if (cached.Count == CacheCapacity)
                {
                    var oldest = cached.MinBy(pair => pair.Value).Key;
                    slot = oldest.ImageIndex;
                    cached.Remove(oldest);
                    oldest.ImageIndex = 0;
                }
                StoreImage(small, slot, photo);
                StoreImage(large, slot, photo);
                cached[item] = ++clock;
                item.ImageIndex = slot;
            }
        }
        finally { loading = false; }
    }

    private static void StoreImage(ImageList list, int slot, Bitmap photo)
    {
        Size size = list.ImageSize;
        using var tile = new Bitmap(size.Width, size.Height);
        using (var graphics = Graphics.FromImage(tile))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            double scale = Math.Min((double)size.Width / photo.Width, (double)size.Height / photo.Height);
            int w = Math.Max(1, (int)Math.Round(photo.Width * scale)), h = Math.Max(1, (int)Math.Round(photo.Height * scale));
            graphics.DrawImage(photo, (size.Width - w) / 2, (size.Height - h) / 2, w, h);
        }
        if (slot == list.Images.Count) list.Images.Add(tile);
        else list.Images[slot] = tile;
    }

    internal void ClearFiles()
    {
        Items.Clear();
        pending.Clear();
        queued.Clear();
        cached.Clear();
        unavailable.Clear();
        small.Images.Clear();
        large.Images.Clear();
        InitImages(small);
        InitImages(large);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    internal void ArrangeTiles()
    {
        if (!IsHandleCreated || View != View.LargeIcon) return;
        const int SetIconSpacing = 0x1035;
        int w = Math.Max(large.ImageSize.Width + 22, LogicalToDeviceUnits(184));
        int h = large.ImageSize.Height + Font.Height * 3 + LogicalToDeviceUnits(14);
        SendMessage(Handle, SetIconSpacing, IntPtr.Zero, (IntPtr)((h << 16) | w));
    }

    protected override void WndProc(ref Message m)
    {
        // WinForms normally toggles checkboxes on double-click. Opening a photo should preserve the batch.
        const int LeftDoubleClick = 0x0203;
        if (m.Msg == LeftDoubleClick)
        {
            var hit = HitTest(new Point(unchecked((int)m.LParam.ToInt64())));
            if (hit.Item != null && !hit.Location.HasFlag(ListViewHitTestLocations.StateImage))
            {
                PreviewRequested?.Invoke(hit.Item);
                return;
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (FocusedItem is { } item) PreviewRequested?.Invoke(item);
        }
        else base.OnKeyDown(e);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { small.Dispose(); large.Dispose(); }
    }
}
