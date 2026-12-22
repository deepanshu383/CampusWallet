using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace CampusWallet
{
    internal sealed class MetricCard : Card
    {
        private readonly string title, amount, note, symbol;
        private readonly Color accent;
        private readonly bool primary;

        public MetricCard(Control parent, bool hero, string title, string amount, string note,
            string symbol, Color accent) : base(parent,hero)
        {
            this.title = title;
            this.amount = amount;
            this.note = note;
            this.symbol = symbol;
            this.accent = accent;
            primary = hero;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = title + " " + amount + ". " + note;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Color foreground = primary ? Color.White : Style.Ink;
            var bounds = new Rectangle(18,15,32,32);
            Color tint = accent == Style.Rust ? Style.Peach : Style.Mint;
            using (var brush = new SolidBrush(primary ? Color.FromArgb(46,Color.White) : tint))
                g.FillEllipse(brush,bounds);
            Style.DrawIcon(g,bounds,symbol,primary ? Color.White : accent,16);
            using (var caption = Style.FontOf(14,true))
            using (var small = Style.FontOf(13))
            {
                TextRenderer.DrawText(g,title,caption,new Rectangle(57,13,Width-65,36),foreground,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g,note,small,new Rectangle(18,89,Width-31,27),
                    primary ? Color.FromArgb(237,233,255) : Style.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
            int size = primary ? 31 : 29;
            using (var test = Style.FontOf(size,true))
            {
                int measured = TextRenderer.MeasureText(amount,test).Width;
                if (measured > Width-30) size = Math.Max(15,size*(Width-30)/measured);
            }
            using (var number = Style.FontOf(size,true))
                TextRenderer.DrawText(g,amount,number,new Rectangle(16,46,Width-24,44),foreground,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class SpendingChart : Card
    {
        private readonly Color[] palette = { Style.Purple, Color.FromArgb(28,184,159),
            Color.FromArgb(255,156,86), Color.FromArgb(85,153,229) };
        private readonly List<KeyValuePair<string,long>> groups;
        private readonly long total;

        public SpendingChart(Control parent, List<Expense> entries) : base(parent)
        {
            groups = entries.GroupBy(x => x.Category)
                .Select(g => new KeyValuePair<string,long>(g.Key,g.Sum(x=>x.MyShare)))
                .Where(pair => pair.Value > 0).OrderByDescending(pair=>pair.Value).ToList();
            total = groups.Sum(pair=>pair.Value);
            if (groups.Count > 4)
            {
                long remaining = groups.Skip(3).Sum(pair=>pair.Value);
                groups.RemoveRange(3,groups.Count-3);
                groups.Add(new KeyValuePair<string,long>("Remaining",remaining));
            }
            AccessibleRole = AccessibleRole.Chart;
            AccessibleName = "Your spending. " + String.Join(", ",groups.Select(g=>g.Key+" "+Style.Cash(g.Value)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 150 || Height < 200) return;
            Graphics g = e.Graphics;
            using (var heading = Style.FontOf(17,true))
                TextRenderer.DrawText(g,"Spending by category",heading,new Point(16,18),Style.Ink);
            int rows = Math.Max(1,groups.Count);
            int rowHeight = Math.Min(36,Math.Max(26,(Height-164)/rows));
            int space = Height-66-rows*rowHeight;
            int diameter = Math.Min(178,Math.Min(Width-64,space-28));
            var ring = new Rectangle((Width-diameter)/2,52+(space-diameter)/2,diameter,diameter);
            float angle = -90;
            int thickness = Math.Max(10,diameter/8);
            using (var pen = new Pen(Style.Pale,thickness))
                g.DrawEllipse(pen,ring);
            using (var font = Style.FontOf(14))
            using (var bold = Style.FontOf(14,true))
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    var pair = groups[i];
                    float sweep = (float)(360.0 * pair.Value / total);
                    float gap = rows == 1 ? 0 : Math.Min(3,sweep/3);
                    using (var arc = new Pen(palette[i],thickness))
                        g.DrawArc(arc,ring,angle+gap/2,sweep-gap);
                    angle += sweep;
                    int y = Height - 16 - (rows-i)*rowHeight;
                    using (var dot = new SolidBrush(palette[i])) g.FillEllipse(dot,21,y+rowHeight/2-5,10,10);
                    TextRenderer.DrawText(g,pair.Key,font,new Rectangle(37,y,Width/2-11,rowHeight),
                        Style.Muted,TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    TextRenderer.DrawText(g,Style.Cash(pair.Value),bold,new Rectangle(Width/2+25,y,Width/2-43,rowHeight),
                        Style.Ink,TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                if (total == 0)
                    TextRenderer.DrawText(g,"Add a trip or bill to start",font,new Rectangle(5,Height-62,Width-10,40),
                        Style.Muted,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                var center = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine;
                int mid = ring.Y + diameter/2;
                if (diameter > 100)
                    TextRenderer.DrawText(g,"Your share",font,new Rectangle(0,mid-25,Width,22),Style.Muted,center);
                string text = Style.Cash(total);
                using (var amount = Style.FontOf(Math.Max(12,Math.Min(23,diameter*12/Math.Max(1,text.Length*10))),true))
                {
                    int y = diameter > 100 ? mid-5 : mid-16;
                    if (TextRenderer.MeasureText(text,amount).Width < diameter-thickness)
                        TextRenderer.DrawText(g,text,amount,new Rectangle(0,y,Width,32),Style.Ink,center);
                    else Style.DrawIcon(g,ring,"\uE8C7",Style.Purple,22);
                }
            }
        }
    }

    internal sealed class ActivityList : DataGridView
    {
        public ActivityList(Control parent, List<Expense> entries, Ledger wallet)
        {
            DoubleBuffered = true;
            BorderStyle = BorderStyle.None;
            BackgroundColor = Color.White;
            AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = false;
            RowHeadersVisible = ColumnHeadersVisible = MultiSelect = false;
            ReadOnly = true;
            GridColor = Style.Line;
            CellBorderStyle = DataGridViewCellBorderStyle.None;
            RowTemplate.Height = 68;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            ScrollBars = ScrollBars.Vertical;
            Columns.Add("Expense","Expense");
            Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;
            parent.Controls.Add(this);
            foreach (Expense item in entries)
            {
                string summary = item.Title+" · "+item.Date.ToString("dd MMM",Style.India)+" · Paid by "+wallet.Name(item.PaidBy)+
                    " · Total "+Style.Cash(item.Total)+" · Your share "+Style.Cash(item.MyShare);
                int i = Rows.Add(summary);
                Rows[i].Tag = item;
                Rows[i].Cells[0].ToolTipText = summary;
            }
        }

        protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0 || Rows[e.RowIndex].Tag == null)
            {
                base.OnCellPainting(e);
                return;
            }
            var entry = (Expense)Rows[e.RowIndex].Tag;
            var area = e.CellBounds;
            var g = e.Graphics;
            var state = g.Save();
            g.SetClip(e.ClipBounds,CombineMode.Intersect);
            g.SmoothingMode = SmoothingMode.None;
            bool selected = Rows[e.RowIndex].Selected;
            using (var fill = new SolidBrush(selected ? Color.FromArgb(246,245,255) : Color.White))
                g.FillRectangle(fill,area);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int top = area.Top;
            var icon = new Rectangle(10,top+14,40,40);
            using (var path = Style.Round(icon,13))
            using (var fill = new SolidBrush(entry.Travel ? Style.Mint : Style.Pale))
                g.FillPath(fill,path);
            string symbol = entry.Travel ? "\uE806" : entry.Category == "Groceries" ? "\uE7BF" : "\uE8A5";
            Style.DrawIcon(g,icon,symbol,entry.Travel ? Style.Teal : Style.Purple,19);
            int right = area.Width-10;
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            using (var title = Style.FontOf(15,true))
            using (var small = Style.FontOf(13))
            {
                int amountWidth = Math.Max(100,TextRenderer.MeasureText(Style.Cash(entry.Total),title).Width+8);
                int leftWidth = right-amountWidth-69;
                string info = entry.Date.ToString("dd MMM",Style.India)+"   ·   "+(entry.Travel ? entry.Mode : entry.Category);
                TextRenderer.DrawText(g,entry.Title,title,new Rectangle(60,top+9,leftWidth,24),Style.Ink,flags);
                TextRenderer.DrawText(g,info,small,new Rectangle(60,top+33,leftWidth,24),Style.Muted,flags);
                TextRenderer.DrawText(g,Style.Cash(entry.MyShare),title,new Rectangle(right-amountWidth,top+9,amountWidth,24),
                    Style.Ink,flags | TextFormatFlags.Right);
                string detail = entry.Shared ? "of "+Style.Cash(entry.Total) : "Personal";
                TextRenderer.DrawText(g,detail,small,new Rectangle(right-amountWidth,top+33,amountWidth,24),
                    Style.Muted,flags | TextFormatFlags.Right);
            }
            using (var line = new Pen(Style.Line)) g.DrawLine(line,10,area.Bottom-1,right,area.Bottom-1);
            g.Restore(state);
            e.Handled = true;
        }
    }
}
