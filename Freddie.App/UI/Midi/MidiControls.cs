using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Freddie.Audio;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

sealed partial class AmpWindow
{
    readonly DispatcherTimer midiTimer = new() { Interval = TimeSpan.FromMilliseconds(10) };
    readonly DispatcherTimer midiNoticeTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    internal Func<MidiSource[]> MidiSources { get; init; } = MidiSource.Scan;
    internal ContextMenu? MidiMenu { get; private set; }
    internal IReadOnlyList<MidiBinding> MidiBindings => midiBindings;
    MidiBinding[] midiBindings = [];
    MidiControl[] midiControls = [];
    string? midiSource, connectedSource, midiError, midiNotice;
    MidiInbox inbox = new();
    IMidiInput? midi;
    Action<int>? midiEditor;

    MidiTarget? MidiAt(Point p)
    {
        if (RackHits.FindDial(p) is { } dial) return MidiTarget.All[dial.Id];
        if (eqPage && Overlay == null) return EqTarget(eqView.Hit(p, sound.Eq));
        return null;
    }

    static MidiTarget? EqTarget(EqHit hit) => hit.Part switch
    {
        EqPart.Trim => MidiTarget.All["Eq.Trim"],
        EqPart.Frequency or EqPart.Width or EqPart.Gain => MidiTarget.All[$"Eq.Band{hit.Index + 1}.{hit.Part}"],
        _ => null
    };

    MidiBinding? Binding(string id) => Array.Find(midiBindings, b => b.Target == id);

    string? MidiHint()
    {
        if (midiBindings.Length == 0) return null;
        var id = (drag ?? hover)?.Id ?? (eqPage ? EqTarget(eqView.Hot)?.Id : null);
        if (id == null || Binding(id) is not { } binding) return null;
        return midi == null ? Locale.Get("midi.offline") : binding.Description();
    }

    void ShowMidiNotice(string? text)
    {
        midiNoticeTimer.Stop();
        midiNotice = text;
        if (text != null) midiNoticeTimer.Start();
    }

    void CloseMidi()
    {
        midiTimer.Stop();
        midi?.Dispose();
        midi = null;
        midiControls = [];
        connectedSource = null;
    }

    static bool MidiUnavailable(Exception ex) => ex is IOException or DllNotFoundException or EntryPointNotFoundException
        or BadImageFormatException or PlatformNotSupportedException or UnauthorizedAccessException;

    MidiSource[] ScanMidi()
    {
        midiError = null;
        try { return MidiSources(); }
        catch (Exception ex) when (MidiUnavailable(ex)) { midiError = Locale.Get("midi.noInputs"); return []; }
    }

    void ConnectMidi(MidiSource? source)
    {
        if (midi != null && source?.Name == connectedSource) return;
        CloseMidi();
        if (source == null) return;
        inbox = new();
        try
        {
            midi = source.Open(inbox);
            connectedSource = source.Name;
            midiError = null;
            midiTimer.Start();
        }
        catch (Exception ex) when (MidiUnavailable(ex))
        {
            midiError = ex is IOException ? ex.Message : Locale.Get("midi.driverFailed");
        }
    }

    void RestoreMidi()
    {
        if (midiBindings.Length == 0 || midiSource == null) { CloseMidi(); return; }
        if (midi == null || connectedSource != midiSource)
            ConnectMidi(ScanMidi().FirstOrDefault(p => p.Name == midiSource));
        // Keep pickup latched on unaffected knobs when editing another mapping.
        midiControls = midiBindings.Select(b =>
            Array.Find(midiControls, c => c.Binding == b) ?? new MidiControl(b)).ToArray();
    }

    internal void PollMidi()
    {
        if (midi == null || closed) return;
        try { midi.Poll(); }
        catch (Exception ex) when (MidiUnavailable(ex))
        {
            midiError = Locale.Get("midi.disconnected");
            CloseMidi();
            midiEditor?.Invoke(-1);
            Draw();
            return;
        }
        if (!inbox.Changed()) return;
        int first = inbox.TakeFirst();
        if (midiEditor != null)
        {
            if (first >= 0) midiEditor(first);
            return;
        }

        var next = sound;
        foreach (var control in midiControls)
        {
            var b = control.Binding;
            int value = inbox.Take(b.Channel, b.CC);
            if (value >= 0) next = control.Move(next, eqView, value);
        }
        if (next == sound) return;
        sound = next;
        Draw();
    }

    void OpenMidiMenu(MidiTarget target)
    {
        var binding = Binding(target.Id);
        var menu = new ContextMenu { MinWidth = 235 };
        menu.Items.Add(new MenuItem { Header = target.Name, IsEnabled = false });
        if (binding != null) menu.Items.Add(new MenuItem { Header = binding.Description(), IsEnabled = false });
        menu.Items.Add(new Separator());
        menu.Items.Add(ActionItem(Locale.Get("midi.learnCc"), () => EditMidi(target, true)));
        menu.Items.Add(ActionItem(binding == null ? Locale.Get("midi.assignCc") : Locale.Get("midi.edit"), () => EditMidi(target, false)));
        var remove = new MenuItem { Header = Locale.Get("midi.remove"), IsEnabled = binding != null };
        remove.Click += (_, _) =>
        {
            midiBindings = midiBindings.Where(b => b.Target != target.Id).ToArray();
            RestoreMidi();
            ShowMidiNotice(Locale.Format("midi.removed", target.Name));
            Draw();
        };
        menu.Items.Add(remove);
        MidiMenu = menu;
        menu.Closed += (_, _) => MidiMenu = null;
        menu.Open(display);
    }

    async Task EditMidi(MidiTarget target, bool learn)
    {
        var existing = Binding(target.Id);
        var (dialog, body) = Dialog(Locale.Get("midi.title"), out var title);
        body.Children.Add(new TextBlock { Text = target.Name, Foreground = Brushes.SandyBrown, FontSize = 16 });
        var input = new ComboBox { Name = "MidiInput", HorizontalAlignment = HorizontalAlignment.Stretch };
        var refresh = new Button { Content = Locale.Get("midi.refresh") };
        var inputs = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        inputs.Children.Add(input);
        Grid.SetColumn(refresh, 1);
        inputs.Children.Add(refresh);
        body.Children.Add(Label(Locale.Get("midi.input")));
        body.Children.Add(inputs);
        var listen = new Button { Name = "MidiLearn", MinWidth = 104, HorizontalContentAlignment = HorizontalAlignment.Center };
        var message = Label("");
        message.VerticalAlignment = VerticalAlignment.Center;
        var prompt = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        Grid.SetColumn(listen, 1);
        prompt.Children.Add(message);
        prompt.Children.Add(listen);
        body.Children.Add(prompt);

        ComboBox Choices(string name, IEnumerable<int> range, int index) => new()
        {
            Name = name, ItemsSource = range.Select(x => x.ToString()).ToArray(),
            SelectedIndex = index, MaxDropDownHeight = 280, HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var channel = Choices("MidiChannel", Enumerable.Range(1, 16), (existing?.Channel ?? 1) - 1);
        var cc = Choices("MidiCC", Enumerable.Range(0, 128), existing?.CC ?? 1);
        NumericUpDown Percent(string name, int value) => new()
        {
            Name = name, Minimum = 0, Maximum = 100, Value = value, Increment = 1, FormatString = "0",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var minimum = Percent("MidiMin", existing?.Minimum ?? 0);
        var maximum = Percent("MidiMax", existing?.Maximum ?? 100);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        void Field(string label, Control box)
        {
            var field = new StackPanel { Spacing = 5, Children = { Label(label), box } };
            Grid.SetColumn(field, row.Children.Count);
            row.Children.Add(field);
        }
        Field(Locale.Get("midi.channel"), channel);
        Field(Locale.Get("midi.cc"), cc);
        Field(Locale.Get("midi.minimum"), minimum);
        Field(Locale.Get("midi.maximum"), maximum);
        body.Children.Add(row);
        var reverse = new CheckBox { Name = "MidiReverse", Content = Locale.Get("midi.reverse"), IsChecked = existing?.Reverse ?? false };
        var pickup = new CheckBox { Name = "MidiPickup", Content = Locale.Get("midi.pickup"), IsChecked = existing?.Pickup ?? false };
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 26, Children = { reverse, pickup } };
        body.Children.Add(options);
        var hint = Label(Locale.Get("midi.pickupHint"));
        hint.Foreground = Brushes.Silver;
        body.Children.Add(hint);
        var warning = Label("");
        warning.Foreground = Brushes.SandyBrown;
        body.Children.Add(warning);
        var apply = ActionButton(Locale.Get("midi.assign"), () => dialog.Close(true));
        AddSettingsButtons(dialog, body, apply);

        bool listening = learn, populating = false;
        MidiSource[] ports = [];
        string? chosen = midiSource;
        string? offline = null;

        MidiBinding? Conflict() => Array.Find(midiBindings, b => b.Target != target.Id &&
            b.Channel == channel.SelectedIndex + 1 && b.CC == cc.SelectedIndex);

        void Describe()
        {
            bool compact = learn && listening;
            title.Text = compact ? Locale.Get("midi.learnHeading") : Locale.Get("midi.heading");
            row.IsVisible = options.IsVisible = hint.IsVisible = apply.IsVisible = !compact;
            listen.Content = compact ? Locale.Get("midi.manual") : listening ? Locale.Get("midi.stopLearn") : Locale.Get("midi.learn");
            listen.IsEnabled = midi != null || listening;
            channel.IsEnabled = cc.IsEnabled = !listening;
            message.Text = midiError ?? (midi == null ? Locale.Get("midi.noSource") :
                listening ? Locale.Get("midi.move") : Locale.Get("midi.ready"));
            var conflict = Conflict();
            bool valid = minimum.Value is >= 0 && maximum.Value is <= 100 && minimum.Value < maximum.Value
                && minimum.Value % 1 == 0 && maximum.Value % 1 == 0;
            warning.Text = !valid ? Locale.Get("midi.invalidRange") :
                conflict != null ? Locale.Format("midi.conflict", MidiTarget.All[conflict.Target].Name) : "";
            warning.IsVisible = !listening && warning.Text.Length > 0;
            apply.Content = conflict != null ? Locale.Get("midi.replace") : existing != null ? Locale.Get("action.save") : Locale.Get("midi.assign");
            apply.IsEnabled = !listening && valid && cc.SelectedIndex >= 0 && channel.SelectedIndex >= 0;
        }

        void ChooseInput()
        {
            if (populating || input.SelectedIndex < 0) return;
            int index = input.SelectedIndex - 1;
            chosen = index < 0 ? null : index < ports.Length ? ports[index].Name : offline;
            ConnectMidi(index >= 0 && index < ports.Length ? ports[index] : null);
            inbox.Clear();
            Describe();
        }

        void Populate(bool initial)
        {
            populating = true;
            ports = ScanMidi();
            if (initial && midiBindings.Length == 0 && chosen == null) chosen = ports.FirstOrDefault()?.Name;
            var labels = new List<string> { Locale.Get("midi.off") };
            labels.AddRange(ports.Select(p => p.Label ?? p.Name));
            int index = chosen == null ? 0 : Array.FindIndex(ports, p => p.Name == chosen) + 1;
            if (chosen != null && index == 0) { offline = chosen; index = labels.Count; labels.Add(Locale.Format("midi.offlineInput", chosen)); }
            input.ItemsSource = labels;
            input.SelectedIndex = index;
            populating = false;
            ChooseInput();
        }

        input.SelectionChanged += (_, _) => ChooseInput();
        refresh.Click += (_, _) => { CloseMidi(); Populate(false); };
        channel.SelectionChanged += (_, _) => Describe();
        cc.SelectionChanged += (_, _) => Describe();
        minimum.ValueChanged += (_, _) => Describe();
        maximum.ValueChanged += (_, _) => Describe();
        listen.Click += (_, _) => { listening = !listening; inbox.Clear(); Describe(); };
        midiEditor = index =>
        {
            if (index < 0) { Describe(); return; }
            if (!listening) return;
            listening = false;
            channel.SelectedIndex = index / 128;
            cc.SelectedIndex = index % 128;
            Describe();
            if (learn && Conflict() == null && apply.IsEnabled) dialog.Close(true);
        };
        try
        {
            Populate(true);
            if (!await dialog.ShowDialog<bool>(this) || closed) return;
            var binding = new MidiBinding(target.Id, channel.SelectedIndex + 1, cc.SelectedIndex,
                (int)minimum.Value!.Value, (int)maximum.Value!.Value, reverse.IsChecked == true, pickup.IsChecked == true);
            var conflict = Conflict();
            midiBindings = [.. midiBindings.Where(b => b.Target != target.Id && b != conflict), binding];
            midiSource = chosen;
            ShowMidiNotice(Locale.Format("midi.assigned", target.Name, binding.Description()));
        }
        finally
        {
            midiEditor = null;
            inbox.Clear();
            if (!closed) { RestoreMidi(); Draw(); }
        }
    }
}
