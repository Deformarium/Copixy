using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Copixy
{
    /// <summary>One way to send a donation: Boosty or a crypto wallet.</summary>
    class Wallet
    {
        public string Name, Network, Address, Logo, Qr, Warning;
    }

    static class Donations
    {
        // Keep these in sync with the "Support" section of README.md,
        // so users can verify the addresses on GitHub.
        public static readonly Wallet[] Wallets =
        {
            new Wallet
            {
                Name = "Bitcoin (BTC)", Network = "Bitcoin network",
                Address = "bc1q9msyefzusdugtema6jrttt7uu3n3963s0qwkdn",
                Logo = "Bitcoin_logo", Qr = "qr-btc",
                Warning = "Send only BTC on the Bitcoin network to this address.",
            },
            new Wallet
            {
                Name = "USDT", Network = "TRON network (TRC20)",
                Address = "TSsUZhbw1hKHczPmtw62SPCKcV1nggNahJ",
                Logo = "USDT_TRC20_logo", Qr = "qr-trc20",
                Warning = "Send only USDT on the TRON network (TRC20) to this address.",
            },
            new Wallet
            {
                Name = "Solana", Network = "SOL, USDT or USDC on the Solana network",
                Address = "CWW3miZCCtF2LFaFUxA8NVG7azju3pwPTzqQSt9Lo3gm",
                Logo = "Solana_sol_logo", Qr = "qr-sol",
                Warning = "Send only SOL or Solana-network tokens (USDT, USDC) to this address.",
            },
        };

        /// <summary>High-quality resize for logos (64 px sources shown at 32 px × DPI).</summary>
        public static Bitmap Scaled(Bitmap src, int px)
        {
            if (src == null) return null;
            if (src.Width == px && src.Height == px) return src;
            var b = new Bitmap(px, px);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, px, px));
            }
            return b;
        }
    }

    /// <summary>Support window (Figma "Support Copixy UI"): Boosty plus crypto wallets with Copy and QR.</summary>
    class SupportForm : DsWindow
    {
        public SupportForm() : base(L.T("Support Copixy"), 560, false)
        {
            SuspendLayout();
            var h = Label(Body, L.T("Support Copixy"), 24, 12, 512, 24, t => t.TextSecondary);
            h.Px = 15; h.Weight = 700;   // Label/Label Lg
            var intro = Paragraph(Body, L.T("Copixy is free and has no ads. If it saves you time, you can support its development."), 24, 42, 512);
            int y = 42 + 16 * intro.Lines + 16;   // texts flow down when a translation wraps

            // --- Boosty ---
            var c = Put(Body, new DsCard(null), 12, y, 536, 64);
            Put(c, new Logo("boosty_logo"), 12, 12, 40, 40);
            int bw = Math.Max(136, ButtonW(L.T("Open Boosty")));
            NameLines(c, "Boosty", L.T("One-time or monthly, by bank card"), 524 - bw - 12 - 76);   // clear of the button
            var boosty = Put(c, new DsButton(L.T("Open Boosty"), DsButton.Kind.Outlined), 524 - bw, 18, bw, 28);
            boosty.Click += delegate { AppInfo.OpenLink(AppInfo.Donate, this); };
            y += 64 + 8;

            var crypto = Label(Body, L.T("Crypto"), 24, y, 200, 24, t => t.TextSecondary);
            crypto.Px = 15; crypto.Weight = 700;   // Label/Label Lg
            y += 32;

            // --- wallets: [address] [Copy] [QR]; Copy is as wide as its longer text, the address field gives way ---
            string copyText = L.T("Copy"), copiedText = L.T("Copied");
            int copyW = Math.Max(64, Math.Max(ButtonW(copyText), ButtonW(copiedText) - 8));   // "Copied" may use 8 px padding (as in English)
            int fieldW = 524 - 12 - 64 - 8 - copyW - 8;
            foreach (var w in Donations.Wallets)
            {
                var wl = w;
                c = Put(Body, new DsCard(null), 12, y, 536, 100);
                Put(c, new Logo(w.Logo), 12, 12, 40, 40);
                NameLines(c, w.Name, L.T(w.Network), 448);
                var addr = Field(c, 12, 60, fieldW, w.Address);
                addr.ReadOnly = true;
                addr.Selectable = true;   // DS Read Only surface; click and select still work
                addr.Box.TabStop = true;
                var copy = Put(c, new DsButton(copyText, DsButton.Kind.Outlined), 12 + fieldW + 8, 60, copyW, 28);
                var timer = new Timer { Interval = 1500 };
                timer.Tick += delegate { timer.Stop(); copy.Text = copyText; copy.Invalidate(); };
                copy.Click += delegate
                {
                    try { Clipboard.SetText(wl.Address); copy.Text = copiedText; copy.Invalidate(); timer.Stop(); timer.Start(); }
                    catch { MessageBox.Show(this, L.T("Couldn't access the clipboard. Select the address and press Ctrl+C."), "Copixy"); }
                };
                Disposed += delegate { timer.Dispose(); };
                var qr = Put(c, new DsButton("QR", DsButton.Kind.Outlined), 460, 60, 64, 28);
                qr.Click += delegate { using (var f = new QrForm(wl)) f.ShowDialog(this); };
                y += 108;
            }

            var note = Put(Body, new DsNote(L.T("Send each coin only on the network shown — a transfer on another network will be lost. " +
                                                "After pasting, check the first and last characters of the address.")) { Boxed = false }, 0, y + 4, 560, 48);
            note.Height = Math.Max(P(48), note.FitHeight());
            y += 4 + (int)Math.Round(note.Height / k) + 12;

            var close = AddButton(L.T("Close"), DsButton.Kind.Fill);
            close.DialogResult = DialogResult.OK;
            AcceptButton = close;
            CancelButton = close;
            SetBody(y, 0);
            ResumeLayout(false);
            Load += delegate { ActiveControl = close; };   // don't start with an address selected
        }

        /// <summary>Design width of a button with this text: text + 12 on each side.</summary>
        int ButtonW(string text) { return (int)Math.Ceiling(Dk.TextWidth(this, text, Dk.Label(this)) / k) + 24; }

        /// <summary>Name (Label Lg 15 Bold) and network (Body Sm 12, Text/Secondary) next to the 40 px logo (gap 24).</summary>
        void NameLines(Control card, string name, string sub, int w)
        {
            var n = Label(card, name, 76, 12, w, 24);
            n.Px = 15; n.Weight = 700;
            Label(card, sub, 76, 36, w, 16, t => t.TextSecondary);
        }

        /// <summary>Logo 40 px, rendered for the screen scale.</summary>
        class Logo : Control
        {
            readonly string set;
            public Logo(string name)
            {
                set = name + "-40";
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var b = Res.Scaled(set, Height);
                if (b == null) return;
                var g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(b, new Rectangle(0, 0, Width, Height));
            }
        }
    }

    /// <summary>Large QR code of one address, for paying from a phone.</summary>
    class QrForm : DsWindow
    {
        readonly Bitmap qr;

        public QrForm(Wallet w) : base(w.Name + " — " + L.T("QR code"), 360, false)
        {
            SuspendLayout();
            Label(Body, L.T(w.Network), 24, 12, 312, 16, t => t.TextSecondary);
            qr = Res.Icon(w.Qr);
            Put(Body, new QrBox(this), 52, 40, 256, 256);
            var addr = Paragraph(Body, w.Address, 24, 308, 312);
            addr.Align = StringAlignment.Center;
            int y = 308 + (int)Math.Round(addr.Height / k) + 12;
            var note = Put(Body, new DsNote(L.T(w.Warning)), 12, y, 336, 40);
            note.Height = note.FitHeight();
            y += (int)Math.Round(note.Height / k) + 12;
            var close = AddButton(L.T("Close"), DsButton.Kind.Fill);
            close.DialogResult = DialogResult.OK;
            AcceptButton = close;
            CancelButton = close;
            SetBody(y, 0);
            ResumeLayout(false);
            Load += delegate { ActiveControl = close; };
        }

        /// <summary>White plate with whole-pixel modules, nearest-neighbour scaled: crisp and easy to scan.</summary>
        class QrBox : Control
        {
            readonly QrForm f;
            public QrBox(QrForm f)
            {
                this.f = f;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                float k = Ds.K(this);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.Fill(g, new RectangleF(0, 0, Width, Height), 8 * k, Color.White);
                if (f.qr == null) return;
                int area = Width - (int)(16 * k);
                int m = Math.Max(1, area / f.qr.Width);
                int s = f.qr.Width * m;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(f.qr, new Rectangle((Width - s) / 2, (Height - s) / 2, s, s));
            }
        }
    }
}
