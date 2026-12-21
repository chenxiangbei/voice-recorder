using System;
using System.Drawing;
using System.Windows.Forms;

namespace Shenglu
{
    public class InputDialog : Form
    {
        private TextBox box;

        public string Value
        {
            get { return box.Text.Trim(); }
        }

        public InputDialog(string title, string hint, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            ClientSize = new Size(Theme.S(420), Theme.S(184));

            Label lblHint = new Label();
            lblHint.Text = hint;
            lblHint.ForeColor = Theme.TextDim;
            lblHint.AutoSize = true;
            lblHint.Location = new Point(Theme.S(24), Theme.S(20));
            Controls.Add(lblHint);

            box = new TextBox();
            box.Text = initial;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Theme.Elevated;
            box.ForeColor = Theme.Text;
            box.Font = new Font("Microsoft YaHei UI", 11f);
            box.MaxLength = 80;
            box.Location = new Point(Theme.S(24), Theme.S(50));
            box.Size = new Size(Theme.S(372), Theme.S(30));
            Controls.Add(box);

            RoundButton cancel = new RoundButton("取消", ButtonKind.Normal);
            cancel.Size = new Size(Theme.S(92), Theme.S(36));
            cancel.Location = new Point(Theme.S(208), Theme.S(128));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            RoundButton ok = new RoundButton("确定", ButtonKind.Primary);
            ok.Size = new Size(Theme.S(92), Theme.S(36));
            ok.Location = new Point(Theme.S(308), Theme.S(128));
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);

            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Shown += delegate
            {
                box.Focus();
                box.SelectAll();
            };
        }
    }

    public class ConfirmDialog : Form
    {
        public ConfirmDialog(string title, string message, string confirmText)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            ClientSize = new Size(Theme.S(430), Theme.S(212));
            KeyPreview = true;

            Label lblTitle = new Label();
            lblTitle.Text = title;
            lblTitle.Font = Theme.FontSection;
            lblTitle.ForeColor = Theme.Text;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(Theme.S(24), Theme.S(22));
            Controls.Add(lblTitle);

            Label lblMsg = new Label();
            lblMsg.Text = message;
            lblMsg.Font = Theme.FontBody;
            lblMsg.ForeColor = Theme.TextDim;
            lblMsg.AutoSize = false;
            lblMsg.Location = new Point(Theme.S(24), Theme.S(56));
            lblMsg.Size = new Size(Theme.S(382), Theme.S(64));
            Controls.Add(lblMsg);

            RoundButton cancel = new RoundButton("取消", ButtonKind.Normal);
            cancel.Size = new Size(Theme.S(92), Theme.S(36));
            cancel.Location = new Point(Theme.S(216), Theme.S(154));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);

            RoundButton ok = new RoundButton(confirmText, ButtonKind.DangerSolid);
            ok.Size = new Size(Theme.S(92), Theme.S(36));
            ok.Location = new Point(Theme.S(316), Theme.S(154));
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Shown += delegate { cancel.Focus(); };
        }
    }
}
