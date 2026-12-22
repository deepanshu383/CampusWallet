using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace CampusWallet
{
    internal static class Style
    {
        public static readonly Color Ink = Color.FromArgb(27,31,60);
        public static readonly Color Muted = Color.FromArgb(97,105,132);
        public static readonly Color Canvas = Color.FromArgb(245,246,252);
        public static readonly Color Line = Color.FromArgb(227,230,241);
        public static readonly Color Purple = Color.FromArgb(97,72,214);
        public static readonly Color Pale = Color.FromArgb(239,236,255);
        public static readonly Color Teal = Color.FromArgb(0,125,104);
        public static readonly Color Mint = Color.FromArgb(223,248,239);
        public static readonly Color Rust = Color.FromArgb(183,81,30);
        public static readonly Color Peach = Color.FromArgb(255,237,223);
        public static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

        public static string Cash(long paise)
        {
            return "₹" + (paise / 100m).ToString(paise % 100 == 0 ? "N0" : "N2",India);
        }

        public static Font FontOf(int pixels, bool bold = false)
        {
            return new Font("Segoe UI",pixels,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        }

        public static GraphicsPath Round(Rectangle area, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius*2,Math.Min(area.Width,area.Height));
            path.AddArc(area.X,area.Y,d,d,180,90);
            path.AddArc(area.Right-d,area.Y,d,d,270,90);
            path.AddArc(area.Right-d,area.Bottom-d,d,d,0,90);
            path.AddArc(area.X,area.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }

        public static void DrawIcon(Graphics graphics, Rectangle area, string symbol, Color color, int size)
        {
            using (var font = new Font("Segoe MDL2 Assets",size,GraphicsUnit.Pixel))
                TextRenderer.DrawText(graphics,symbol,font,area,color,TextFormatFlags.HorizontalCenter |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        public static Label TextOn(Control parent, string text, int x, int y, int w, int h,
            int size = 14, bool bold = false, Color? color = null)
        {
            var label = new Label {
                Text = text, AutoSize = false, AutoEllipsis = true, UseMnemonic = false,
                Font = FontOf(size,bold), BackColor = Color.Transparent, ForeColor = color ?? Ink,
                TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(x,y,w,h)
            };
            parent.Controls.Add(label);
            return label;
        }

        public static WalletButton ButtonOn(Control parent, string text, int x, int y, int w, int h,
            Action action, bool primary = false)
        {
            var button = new WalletButton {
                Text = text, Font = FontOf(14,true), Fill = primary ? Purple : Color.White,
                BackColor = parent is Card ? Color.White : parent.BackColor,
                ForeColor = primary ? Color.White : Ink, Outline = !primary,
                Bounds = new Rectangle(x,y,w,h)
            };
            button.Click += delegate { TryAction(parent.FindForm(),action); };
            parent.Controls.Add(button);
            return button;
        }

        public static DataGridView Table(Control parent, params string[] headers)
        {
            var table = new DataGridView {
                BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, AllowUserToResizeColumns = false,
                RowHeadersVisible = false, ReadOnly = true, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, GridColor = Line,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false, ColumnHeadersHeight = 36,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                Font = FontOf(14), ScrollBars = ScrollBars.Vertical
            };
            table.DefaultCellStyle = new DataGridViewCellStyle {
                BackColor = Color.White, ForeColor = Ink, SelectionBackColor = Pale,
                SelectionForeColor = Purple, Padding = new Padding(9,0,5,0), Font = FontOf(14)
            };
            table.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle {
                BackColor = Canvas, ForeColor = Muted, Font = FontOf(13,true),
                Padding = new Padding(9,0,5,0), SelectionBackColor = Canvas,
                Alignment = DataGridViewContentAlignment.MiddleLeft
            };
            table.RowTemplate.Height = 47;
            foreach (string header in headers)
            {
                var column = new DataGridViewTextBoxColumn {
                    HeaderText = header, SortMode = DataGridViewColumnSortMode.NotSortable,
                    FillWeight = header == "Description" || header == "Route" ? 170 : 100
                };
                if (header == "Your share" || header == "Amount" || header == "Total")
                {
                    column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                table.Columns.Add(column);
            }
            parent.Controls.Add(table);
            return table;
        }

        public static void TryAction(IWin32Window owner, Action action)
        {
            try { action(); }
            catch (Exception error) { MessageBox.Show(owner,error.Message,"Campus Wallet",
                MessageBoxButtons.OK,MessageBoxIcon.Information); }
        }
    }

    internal sealed class WalletButton : Button
    {
        public Color Fill;
        public bool Outline;
        public string Symbol;
        private bool hover;

        public WalletButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint,true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = Enabled ? ForeColor : Color.FromArgb(167,172,195);
            var rect = new Rectangle(1,1,Width-3,Height-3);
            using (var shape = Style.Round(rect,10))
            using (var fill = new SolidBrush(Fill))
            using (var border = new Pen(Focused && ShowFocusCues ? Style.Purple : Style.Line))
            {
                g.FillPath(fill,shape);
                if (hover && Enabled)
                {
                    using (var shade = new SolidBrush(Color.FromArgb(22,Style.Ink)))
                        g.FillPath(shade,shape);
                }
                if (Outline || (Focused && ShowFocusCues)) g.DrawPath(border,shape);
            }
            bool left = TextAlign == ContentAlignment.MiddleLeft;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (Symbol != null)
            {
                int start = left ? 12 : Math.Max(3,(Width-TextRenderer.MeasureText(Text,Font).Width-27)/2);
                Style.DrawIcon(g,new Rectangle(start,0,24,Height),Symbol,ink,17);
                rect.X = start+31;
                rect.Width = Width-rect.X-4;
            }
            else flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,Text,Font,rect,ink,flags);
        }
    }

    internal class Card : Panel
    {
        private readonly bool accent;
        public Card(Control parent, bool dark = false)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,true);
            BackColor = Color.Transparent;
            accent = dark;
            parent.Controls.Add(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 6 || Height < 6) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new Rectangle(1,1,Width-3,Height-4);
            using (var path = Style.Round(area,18))
            {
                if (accent)
                {
                    using (var gradient = new LinearGradientBrush(area, Color.FromArgb(76,57,195),
                        Color.FromArgb(130,96,239),20f))
                        g.FillPath(gradient,path);
                    var state = g.Save();
                    g.SetClip(path,CombineMode.Intersect);
                    using (var pen = new Pen(Color.FromArgb(46, Color.White),1.4f))
                        for (int n = 0; n < 10; n++)
                        {
                            int radius = 40 + n*9;
                            g.DrawEllipse(pen,Width+14-radius,Height+5-radius,radius*2,radius*2);
                        }
                    g.Restore(state);
                }
                else
                {
                    g.FillPath(Brushes.White,path);
                    using (var pen = new Pen(Style.Line)) g.DrawPath(pen,path);
                }
            }
        }
    }
}
