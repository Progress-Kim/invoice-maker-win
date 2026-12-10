using System;
using System.Drawing;
using System.Windows.Forms;
using InvoiceMaker.Infrastructure;

namespace InvoiceMaker;

internal readonly record struct ToastAction(string Label, Action Invoke);

/// <summary>
/// 화면 아래에 잠깐 뜨는 알림 막대. 저장 완료·오프라인 안내·오류를 버튼과 함께 보여 준다.
/// </summary>
internal sealed class ToastBar : Panel
{
    private const int RightPadding = 12;
    private const int MessageGap = 10;

    private readonly Label _message;
    private readonly FlowLayoutPanel _actions;
    private readonly System.Windows.Forms.Timer _timer;

    public ToastBar()
    {
        Visible = false;
        Height = 58;
        BackColor = Color.FromArgb(24, 28, 36);
        ForeColor = Color.WhiteSmoke;

        _message = new Label
        {
            AutoSize = false,
            ForeColor = Color.WhiteSmoke,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(18, 0, 6, 0),
            AutoEllipsis = true,
            Font = new Font("Malgun Gothic", 9.75f, FontStyle.Regular, GraphicsUnit.Point),
        };

        _actions = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };

        Controls.Add(_message);
        Controls.Add(_actions);

        _timer = new System.Windows.Forms.Timer();
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Visible = false;
        };
    }

    /// <summary>알림을 띄운다. seconds가 0 이하면 직접 닫을 때까지 남는다.</summary>
    public void ShowMessage(string message, int seconds, params ToastAction[] actions)
    {
        _timer.Stop();
        _message.Text = message ?? string.Empty;

        _actions.SuspendLayout();
        while (_actions.Controls.Count > 0)
        {
            Control oldest = _actions.Controls[0];
            _actions.Controls.RemoveAt(0);
            oldest.Dispose();
        }

        foreach (ToastAction action in actions ?? Array.Empty<ToastAction>())
        {
            var button = new Button
            {
                Text = action.Label,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(62, 70, 86),
                ForeColor = Color.White,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(10, 3, 10, 3),
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false,
                Font = new Font("Malgun Gothic", 9f, FontStyle.Regular, GraphicsUnit.Point),
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(104, 114, 134);

            ToastAction captured = action;
            button.Click += (_, _) =>
            {
                HideToast();
                try
                {
                    captured.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Error("알림 동작", ex);
                }
            };
            _actions.Controls.Add(button);
        }

        _actions.ResumeLayout(true);

        Visible = true;
        BringToFront();
        PerformLayout();

        if (seconds > 0)
        {
            _timer.Interval = seconds * 1000;
            _timer.Start();
        }
    }

    public void HideToast()
    {
        _timer.Stop();
        Visible = false;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);

        int actionsWidth = _actions.Controls.Count > 0 ? _actions.PreferredSize.Width : 0;
        int actionsHeight = _actions.Controls.Count > 0 ? _actions.PreferredSize.Height : 0;
        int maxActionsWidth = Math.Max(0, Width / 2);

        if (actionsWidth > maxActionsWidth)
        {
            actionsWidth = maxActionsWidth;
        }

        int actionsLeft = Math.Max(0, Width - actionsWidth - RightPadding);
        _actions.Bounds = new Rectangle(
            actionsLeft,
            Math.Max(0, (Height - actionsHeight) / 2),
            Math.Max(0, Width - actionsLeft - RightPadding),
            Math.Max(0, actionsHeight));

        _message.Bounds = new Rectangle(
            0,
            0,
            Math.Max(0, actionsLeft - MessageGap),
            Height);
    }
}
