using System.Text;

namespace WinUiaMcp.TestApp;

/// <summary>
/// A small app that opens the native dialogs the MCP server has to drive, the way a real app
/// does: a main form that owns a modal dialog. Usage:
///   WinUiaMcp.TestApp.exe &lt;mode&gt; --out &lt;result file&gt; [--dir &lt;initial folder&gt;] [--file &lt;initial name&gt;]
/// Modes: open, open-nofilter, save, folder, msgbox, taskdialog, form, bystander.
/// The result file gets one line: "OK|&lt;path&gt;", "CANCEL", the pressed button, or the form state.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var mode = args.Length > 0 ? args[0] : "form";
        string? Arg(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        var outFile = Arg("--out");
        var dir = Arg("--dir");
        var file = Arg("--file");

        var main = new Form
        {
            Text = mode == "bystander" ? "UIA Bystander" : $"UIA TestApp ({mode})",
            Width = 640,
            Height = 420,
            StartPosition = FormStartPosition.Manual,
            Location = mode == "bystander" ? new Point(700, 80) : new Point(40, 40),
        };

        void Write(string line)
        {
            if (outFile is not null) File.WriteAllText(outFile, line + Environment.NewLine, Encoding.UTF8);
        }

        if (mode == "form" || mode == "bystander")
        {
            BuildForm(main, Write);
            Application.Run(main);
            return 0;
        }

        main.Shown += (_, _) =>
        {
            // Let the form paint, then open the dialog owned by it (like Avalonia's storage provider).
            var t = new System.Windows.Forms.Timer { Interval = 300 };
            t.Tick += (_, _) =>
            {
                t.Stop();
                Write(RunDialog(mode, main, dir, file));
                main.Close();
            };
            t.Start();
        };
        Application.Run(main);
        return 0;
    }

    private static string RunDialog(string mode, Form owner, string? dir, string? file)
    {
        switch (mode)
        {
            case "open":
            case "open-nofilter":
            {
                using var d = new OpenFileDialog { Title = "Open test file", CheckFileExists = true };
                if (mode == "open") d.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
                if (dir is not null) d.InitialDirectory = dir;
                return d.ShowDialog(owner) == DialogResult.OK ? "OK|" + d.FileName : "CANCEL";
            }
            case "save":
            {
                using var d = new SaveFileDialog { Title = "Save test file", Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*", OverwritePrompt = true };
                if (dir is not null) d.InitialDirectory = dir;
                if (file is not null) d.FileName = file;
                return d.ShowDialog(owner) == DialogResult.OK ? "OK|" + d.FileName : "CANCEL";
            }
            case "folder":
            {
                using var d = new FolderBrowserDialog { Description = "Pick a test folder", UseDescriptionForTitle = true };
                if (dir is not null) d.InitialDirectory = dir;
                return d.ShowDialog(owner) == DialogResult.OK ? "OK|" + d.SelectedPath : "CANCEL";
            }
            case "msgbox":
            {
                var r = MessageBox.Show(owner, "Save changes to the layout before closing?", "UIA TestApp", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                return r.ToString();
            }
            case "taskdialog":
            {
                var page = new TaskDialogPage
                {
                    Caption = "UIA TestApp",
                    Heading = "The camera disconnected.",
                    Text = "Reconnect now or keep working offline.",
                    Buttons = { new TaskDialogButton("Reconnect"), new TaskDialogButton("Work offline"), TaskDialogButton.Cancel },
                };
                var r = TaskDialog.ShowDialog(owner, page);
                return r.Text ?? "";
            }
            default:
                return "UNKNOWN_MODE";
        }
    }

    private static void BuildForm(Form f, Action<string> write)
    {
        var name = new TextBox { Name = "nameBox", Left = 20, Top = 20, Width = 300, AccessibleName = "Name" };
        var check = new CheckBox { Name = "enableBox", Left = 20, Top = 60, Width = 200, Text = "Enable alarms" };
        var combo = new ComboBox { Name = "paletteBox", Left = 20, Top = 100, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Palette" };
        combo.Items.AddRange(["Iron", "Rainbow", "Gray"]);
        combo.SelectedIndex = 0;
        var list = new ListBox { Name = "unitList", Left = 20, Top = 140, Width = 200, Height = 80, AccessibleName = "Unit" };
        list.Items.AddRange(["Celsius", "Fahrenheit", "Kelvin"]);
        var apply = new Button { Name = "applyButton", Left = 20, Top = 240, Width = 120, Text = "Apply" };
        var status = new Label { Name = "statusLabel", Left = 160, Top = 245, Width = 400, Text = "Not applied" };
        apply.Click += (_, _) =>
        {
            var state = $"name={name.Text};check={check.Checked};combo={combo.SelectedItem};list={list.SelectedItem}";
            status.Text = "Applied: " + state;
            write(state);
        };
        f.Controls.AddRange([name, check, combo, list, apply, status]);
    }
}
