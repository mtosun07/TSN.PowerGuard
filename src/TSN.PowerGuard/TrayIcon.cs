using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using TSN.PowerGuard.Ipc;

namespace TSN.PowerGuard
{
    /// <summary>
    /// The icon in the notification area. Its shape and colour both express the combined status of the power and
    /// internet watchers; a click opens the management window.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        public TrayIcon(AppSession session, Action open, Action exit)
        {
            _session = session;
            var size = SystemInformation.SmallIconSize;
            _icons = new[]
            {
                DrawOff(size),
                DrawNormal(size),
                DrawAttention(size),
                DrawAlarm(size),
                DrawBackupNetwork(size)
            };
            _openItem = new ToolStripMenuItem(string.Empty, null, (sender, e) => open());
            _openFont = new Font(_openItem.Font, FontStyle.Bold);
            _openItem.Font = _openFont;
            _statusItem = new ToolStripMenuItem(string.Empty) { Enabled = false };
            _powerPauseItem = new ToolStripMenuItem(string.Empty, null, OnTogglePowerPauseClick);
            _internetPauseItem = new ToolStripMenuItem(string.Empty, null, OnToggleInternetPauseClick);
            _bothPauseItem = new ToolStripMenuItem(string.Empty, null, OnToggleBothPauseClick);
            _exitItem = new ToolStripMenuItem(string.Empty, null, (sender, e) => exit());
            _menu = new ContextMenuStrip();
            _menu.Items.AddRange(new ToolStripItem[]
            {
                _openItem,
                _statusItem,
                new ToolStripSeparator(),
                _powerPauseItem,
                _internetPauseItem,
                _bothPauseItem,
                new ToolStripSeparator(),
                _exitItem
            });
            _icon = new NotifyIcon { ContextMenuStrip = _menu };
            _icon.MouseClick += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    open();
            };
            _icon.BalloonTipClicked += OnNoticeClicked;
            _session.StatusChanged += OnChanged;
            _session.SettingsChanged += OnChanged;
            Refresh();
            _icon.Visible = true;
        }



        private const string _nameKey = "app.name";
        private const string _openKey = "tray.open";
        private const string _pausePowerKey = "tray.pausePower";
        private const string _resumePowerKey = "tray.resumePower";
        private const string _pauseInternetKey = "tray.pauseInternet";
        private const string _resumeInternetKey = "tray.resumeInternet";
        private const string _pauseBothKey = "tray.pauseBoth";
        private const string _resumeBothKey = "tray.resumeBoth";
        private const string _exitKey = "tray.exit";
        private const string _separator = ": ";
        private const string _ellipsis = "...";
        private const int _maximumTextLength = 63;
        private const int _noticeMilliseconds = 10000;

        private static readonly Color _offColor = Color.FromArgb(110, 118, 129);
        private static readonly Color _normalColor = Color.FromArgb(46, 125, 50);
        private static readonly Color _attentionColor = Color.FromArgb(214, 130, 0);
        private static readonly Color _alarmColor = Color.FromArgb(183, 28, 28);
        private static readonly Color _backupColor = Color.FromArgb(31, 95, 168);
        private static readonly PointF[] _bolt = { new PointF(0.58F, 0.12F), new PointF(0.28F, 0.56F), new PointF(0.47F, 0.56F), new PointF(0.41F, 0.90F), new PointF(0.73F, 0.42F), new PointF(0.53F, 0.42F) };

        private readonly AppSession _session;
        private readonly Icon[] _icons;
        private readonly ToolStripMenuItem _openItem;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _powerPauseItem;
        private readonly ToolStripMenuItem _internetPauseItem;
        private readonly ToolStripMenuItem _bothPauseItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly Font _openFont;
        private readonly ContextMenuStrip _menu;
        private readonly NotifyIcon _icon;
        private Action _noticeClicked;



        private void OnTogglePowerPauseClick(object sender, EventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.PausedUntil.HasValue)
                _session.Send(IpcMessage.Resume());
            else
                _session.Send(IpcMessage.Pause(_session.Settings.DefaultSuppressMinutes));
        }
        private void OnToggleInternetPauseClick(object sender, EventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.InternetPausedUntil.HasValue)
                _session.Send(IpcMessage.ResumeInternet());
            else
                _session.Send(IpcMessage.PauseInternet(_session.Settings.DefaultSuppressMinutes));
        }
        private void OnToggleBothPauseClick(object sender, EventArgs e)
        {
            var status = _session.Status;
            if (status != null && status.PausedUntil.HasValue && status.InternetPausedUntil.HasValue)
                _session.Send(IpcMessage.ResumeBoth());
            else
                _session.Send(IpcMessage.PauseBoth(_session.Settings.DefaultSuppressMinutes));
        }
        private void Refresh()
        {
            var translator = _session.Translator;
            var status = _session.Status;
            var level = StatusFormatter.GetLevel(status);
            var text = translator[_nameKey] + _separator + StatusFormatter.DescribeTrayTooltip(_session);
            _openItem.Text = translator[_openKey];
            _statusItem.Text = StatusFormatter.GetSymbol(level) + " " + StatusFormatter.DescribeTrayTooltip(_session);
            var powerPaused = status != null && status.PausedUntil.HasValue;
            var internetPaused = status != null && status.InternetPausedUntil.HasValue;
            _powerPauseItem.Enabled = status != null && status.PowerWatcherEnabled && (_session.CanChange || powerPaused);
            _powerPauseItem.Text = translator[powerPaused ? _resumePowerKey : _pausePowerKey];
            _internetPauseItem.Enabled = status != null && status.InternetWatcherEnabled && (_session.CanChange || internetPaused);
            _internetPauseItem.Text = translator[internetPaused ? _resumeInternetKey : _pauseInternetKey];
            _bothPauseItem.Enabled = status != null && (status.PowerWatcherEnabled || status.InternetWatcherEnabled) && (_session.CanChange || (powerPaused && internetPaused));
            _bothPauseItem.Text = translator[powerPaused && internetPaused ? _resumeBothKey : _pauseBothKey];
            _exitItem.Text = translator[_exitKey];
            _icon.Icon = _icons[(int)level];
            _icon.Text = text.Length > _maximumTextLength ? text.Substring(0, _maximumTextLength - _ellipsis.Length) + _ellipsis : text;
        }
        private void OnChanged(object sender, EventArgs e) => Refresh();
        private void OnNoticeClicked(object sender, EventArgs e) => _noticeClicked?.Invoke();

        private static Icon ToIcon(Bitmap bitmap)
        {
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
        private static Graphics CreateGraphics(Bitmap bitmap)
        {
            var graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return graphics;
        }
        private static Icon DrawNormal(Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (var graphics = CreateGraphics(bitmap))
            using (var brush = new SolidBrush(_normalColor))
            {
                graphics.FillEllipse(brush, 0, 0, size.Width - 1, size.Height - 1);
                graphics.FillPolygon(Brushes.White, _bolt.Select(x => new PointF(x.X * size.Width, x.Y * size.Height)).ToArray());
                return ToIcon(bitmap);
            }
        }
        private static Icon DrawOff(Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (var graphics = CreateGraphics(bitmap))
            using (var brush = new SolidBrush(_offColor))
            using (var pen = new Pen(Color.White, Math.Max(1.5F, size.Width * 0.12F)))
            {
                graphics.FillRectangle(brush, 1, 1, size.Width - 3, size.Height - 3);
                graphics.DrawRectangle(pen, size.Width * 0.28F, size.Height * 0.28F, size.Width * 0.44F, size.Height * 0.44F);
                return ToIcon(bitmap);
            }
        }
        private static Icon DrawAttention(Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (var graphics = CreateGraphics(bitmap))
            using (var brush = new SolidBrush(_attentionColor))
            {
                graphics.FillRectangle(brush, 1, 1, size.Width - 3, size.Height - 3);
                var barWidth = size.Width * 0.18F;
                var top = size.Height * 0.22F;
                var height = size.Height * 0.56F;
                graphics.FillRectangle(Brushes.White, size.Width * 0.24F, top, barWidth, height);
                graphics.FillRectangle(Brushes.White, size.Width * 0.58F, top, barWidth, height);
                return ToIcon(bitmap);
            }
        }
        private static Icon DrawAlarm(Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (var graphics = CreateGraphics(bitmap))
            using (var brush = new SolidBrush(_alarmColor))
            {
                var triangle = new[] { new PointF(size.Width * 0.5F, size.Height * 0.04F), new PointF(size.Width * 0.96F, size.Height * 0.92F), new PointF(size.Width * 0.04F, size.Height * 0.92F) };
                graphics.FillPolygon(brush, triangle);
                var barW = size.Width * 0.16F;
                graphics.FillRectangle(Brushes.White, (size.Width - barW) * 0.5F, size.Height * 0.30F, barW, size.Height * 0.34F);
                graphics.FillRectangle(Brushes.White, (size.Width - barW) * 0.5F, size.Height * 0.72F, barW, size.Height * 0.13F);
                return ToIcon(bitmap);
            }
        }
        private static Icon DrawBackupNetwork(Size size)
        {
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (var graphics = CreateGraphics(bitmap))
            using (var brush = new SolidBrush(_backupColor))
            {
                graphics.FillRectangle(brush, 1, 1, size.Width - 3, size.Height - 3);
                graphics.FillPolygon(Brushes.White, _bolt.Select(x => new PointF(x.X * size.Width * 0.85F, x.Y * size.Height)).ToArray());
                var badge = new[] { new PointF(size.Width * 0.78F, size.Height * 0.08F), new PointF(size.Width * 0.96F, size.Height * 0.38F), new PointF(size.Width * 0.60F, size.Height * 0.38F) };
                graphics.FillPolygon(Brushes.Gold, badge);
                return ToIcon(bitmap);
            }
        }

        /// <summary>Shows a notice next to the icon. Clicking it runs <paramref name="clicked"/>.</summary>
        /// <param name="text">The text of the notice.</param>
        /// <param name="clicked">What to do when the notice is clicked.</param>
        public void ShowNotice(string text, Action clicked)
        {
            _noticeClicked = clicked;
            _icon.ShowBalloonTip(_noticeMilliseconds, _session.Translator[_nameKey], text, ToolTipIcon.Info);
        }
        public void Dispose()
        {
            _icon.BalloonTipClicked -= OnNoticeClicked;
            _session.StatusChanged -= OnChanged;
            _session.SettingsChanged -= OnChanged;
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            _openItem.Dispose();
            _statusItem.Dispose();
            _powerPauseItem.Dispose();
            _internetPauseItem.Dispose();
            _bothPauseItem.Dispose();
            _exitItem.Dispose();
            _openFont.Dispose();
            foreach (var icon in _icons)
                icon.Dispose();
        }
    }
}