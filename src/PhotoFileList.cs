using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace SimpleFileRenamer;

internal sealed class PhotoFileList : ListView
{
    internal sealed class DisplayMode(UiString name, Size thumbnailSize, int tileWidth = 0)
    {
        internal readonly ImageList Thumbnails = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = thumbnailSize };
        internal int TileWidth { get; } = tileWidth;
        internal UiString Name { get; } = name;
    }

    // All modes share the same item indices and cache slots. Decode a visible photo once at the largest size.
    private const int CacheCapacity = 144;
    internal DisplayMode[] Modes { get; } =
    [
        new(UiText.ExtraLargeTiles, new(154, 104), 184),
        new(UiText.LargeTiles, new(112, 76), 144),
        new(UiText.MediumTiles, new(80, 54), 112),
        new(UiText.SmallTiles, new(48, 32), 84),
        new(UiText.List, new(36, 32))
    ];
    private DisplayMode activeMode;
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
        // Keep native checkbox, text, focus and selection painting; request photos only for painted items.
        OwnerDraw = true;
        DrawSubItem += (_, e) => e.DrawDefault = true;
        DrawItem += (_, e) => { e.DrawDefault = true; RequestImage(e.Item); };
        foreach (var mode in Modes) InitImages(mode.Thumbnails);
        SmallImageList = Modes[^1].Thumbnails;
        activeMode = Modes[0];
        SetDisplayMode(activeMode);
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
                Size size = Modes[0].Thumbnails.ImageSize;
                using var photo = await Task.Run(() => PhotoPreview.Read(path, size));
                queued.Remove(item);
                if (IsDisposed || Disposing) return;
                if (item.ListView != this) continue;
                if ((string)item.Tag! != path) { Invalidate(item.Bounds); continue; }
                if (photo is null) { unavailable.Add(item); continue; }
                if (!ClientRectangle.IntersectsWith(item.Bounds)) continue;
                int slot = cached.Count + 1;
                if (cached.Count == CacheCapacity)
                {
                    var oldest = cached.MinBy(pair => pair.Value).Key;
                    slot = oldest.ImageIndex;
                    cached.Remove(oldest);
                    oldest.ImageIndex = 0;
                }
                foreach (var mode in Modes) StoreImage(mode.Thumbnails, slot, photo);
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
        foreach (var mode in Modes)
        {
            mode.Thumbnails.Images.Clear();
            InitImages(mode.Thumbnails);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    internal nint HeaderHandle => SendMessage(Handle, 0x101F, 0, 0); // LVM_GETHEADER

    internal void SetDisplayMode(DisplayMode mode)
    {
        activeMode = mode;
        if (mode.TileWidth == 0) View = View.Details;
        else
        {
            LargeImageList = mode.Thumbnails;
            View = View.LargeIcon;
            ArrangeTiles();
        }
    }

    internal void ArrangeTiles()
    {
        if (!IsHandleCreated || View != View.LargeIcon) return;
        const int SetIconSpacing = 0x1035;
        Size thumbnail = activeMode.Thumbnails.ImageSize;
        int w = Math.Max(thumbnail.Width + 22, LogicalToDeviceUnits(activeMode.TileWidth));
        int h = thumbnail.Height + Font.Height * 3 + LogicalToDeviceUnits(14);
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
        if (disposing)
            foreach (var mode in Modes) mode.Thumbnails.Dispose();
    }
}
