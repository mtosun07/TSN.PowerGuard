using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace TSN.PowerGuard
{
    /// <summary>
    /// The icon in the notification area. Its colour follows the status of the watcher; a click opens the
    /// management window.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        public TrayIcon(AppSession session, Action open, Action exit)
        {
            _session = session;
            _icons = _colors.Select(x => Draw(x, SystemInformation.SmallIconSize)).ToArray();
            _openItem = new ToolStripMenuItem(string.Empty, null, (sender, e) => open());
            _openFont = new Font(_openItem.Font, FontStyle.Bold);
            _openItem.Font = _openFont;
            _exitItem = new ToolStripMenuItem(string.Empty, null, (sender, e) => exit());
            _menu = new ContextMenuStrip();
            _menu.Items.AddRange(new ToolStripItem[] { _openItem, new ToolStripSeparator(), _exitItem });
            _icon = new NotifyIcon { ContextMenuStrip = _menu };
            _icon.MouseClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    open();
            };
            _session.StatusChanged += OnChanged;
            _session.SettingsChanged += OnChanged;
            Refresh();
            _icon.Visible = true;
        }



        private const string _nameKey = "app.name";
        private const string _openKey = "tray.open";
        private const string _exitKey = "tray.exit";
        private const string _separator = ": ";
        private const string _ellipsis = "...";
        private const int _maximumTextLength = 63;

        private static readonly Color[] _colors = { Color.FromArgb(110, 118, 129), Color.FromArgb(46, 125, 50), Color.FromArgb(214, 130, 0), Color.FromArgb(183, 28, 28) };
        private static readonly PointF[] _bolt = { new PointF(0.58F, 0.10F), new PointF(0.26F, 0.56F), new PointF(0.47F, 0.56F), new PointF(0.40F, 0.92F), new PointF(0.75F, 0.42F), new PointF(0.53F, 0.42F) };

        private readonly AppSession _session;
        private readonly Icon[] _icons;
        private readonly ToolStripMenuItem _openItem;
        private readonly Font _openFont;
        private readonly ToolStripMenuItem _exitItem;
        private readonly ContextMenuStrip _menu;
        private readonly NotifyIcon _icon;



        private void Refresh()
        {
            var translator = _session.Translator;
            var text = translator[_nameKey] + _separator + StatusFormatter.DescribeState(_session);
            _openItem.Text = translator[_openKey];
            _exitItem.Text = translator[_exitKey];
            _icon.Icon = _icons[(int)StatusFormatter.GetLevel(_session.Status)];
            _icon.Text = text.Length > _maximumTextLength ? text.Substring(0, _maximumTextLength - _ellipsis.Length) + _ellipsis : text;
        }
        private void OnChanged(object sender, EventArgs e) => Refresh();

        private static Icon Draw(Color color, Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                using (var brush = new SolidBrush(color))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.FillEllipse(brush, 0, 0, size.Width - 1, size.Height - 1);
                    graphics.FillPolygon(Brushes.White, _bolt.Select(x => new PointF(x.X * size.Width, x.Y * size.Height)).ToArray());
                }
                var handle = bitmap.GetHicon();
                try
                {
                    using (var icon = Icon.FromHandle(handle))
                        return (Icon)icon.Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(handle);
                }
            }
        }

        public void Dispose()
        {
            _session.StatusChanged -= OnChanged;
            _session.SettingsChanged -= OnChanged;
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            _openItem.Dispose();
            _exitItem.Dispose();
            _openFont.Dispose();
            foreach (var icon in _icons)
                icon.Dispose();
        }
    }
}