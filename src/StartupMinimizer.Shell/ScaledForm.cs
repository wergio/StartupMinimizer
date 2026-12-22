namespace StartupMinimizer.Shell;

/// <summary>
/// A window of this application, with the one thing every window of it needs: sizes written
/// once and read on whatever screen the window opens on.
/// </summary>
/// <remarks>
/// The system font grows with the DPI while a size written in raw pixels does not, so on a
/// 240 DPI screen a window that did not scale would show its text cut short — which is what a
/// list of full paths cannot afford.
/// </remarks>
internal abstract class ScaledForm : Form
{
    /// <summary>
    /// A size measured on a 96 DPI screen, in the pixels of the screen in use.
    /// </summary>
    protected Size Scaled(int width, int height) => LogicalToDeviceUnits(new Size(width, height));

    /// <inheritdoc cref="Scaled(int, int)" />
    protected Padding ScaledPadding(int left, int top, int right, int bottom) => new(
        LogicalToDeviceUnits(left),
        LogicalToDeviceUnits(top),
        LogicalToDeviceUnits(right),
        LogicalToDeviceUnits(bottom));

    /// <summary>
    /// Makes a button as wide as its text, whatever the language, and never narrower than usual.
    /// </summary>
    protected Button Fitted(Button button)
    {
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = Scaled(75, 0);

        return button;
    }

    /// <summary>
    /// Gives a control the margins that make what is seen of it begin where the others do.
    /// </summary>
    /// <remarks>
    /// The text of a label begins a sixth of its height inside the label, which is how Windows
    /// draws text; the other controls fill their bounds.
    /// </remarks>
    protected T Aligned<T>(T control)
        where T : Control
    {
        var side = LogicalToDeviceUnits(4);
        var inset = control is Label ? (int)Math.Ceiling(control.Font.Height / 6.0) : 0;

        control.Margin = new Padding(side - inset, 0, side, 0);
        control.Anchor = AnchorStyles.Left;

        return control;
    }

    /// <summary>Controls side by side, centered on the same line.</summary>
    protected FlowLayoutPanel AlignedRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty, Anchor = AnchorStyles.Left };
        row.Controls.AddRange([.. controls.Select(Aligned)]);

        return row;
    }
}
