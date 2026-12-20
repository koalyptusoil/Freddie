using Freddie.Dsp;
using Freddie.Localization;
using SkiaSharp;

namespace Freddie.App;

sealed partial class PanelArt
{
    readonly SKBitmap tunerCase = new(W, StageBottom - StageTop);

    void BuildTuner()
    {
        using var canvas = new SKCanvas(tunerCase);
        c = canvas; c.Translate(0, -StageTop);
        Gradient(0, StageTop, W, StageBottom - StageTop, 0, 0x0A0B0C, 0x202222, 0x0F1011);
        Grain(0, StageTop, W, StageBottom - StageTop, 0, false, 123);
        Shadow(39, 196, 1128, 521, 14, 11);
        Gradient(34, 182, 1132, 529, 14, 0x737577, 0x252728, 0x08090B);
        Fascia(36, 184, 1128, 519, 12);
        foreach (int x in new[] { 55, 1145 })
            foreach (int y in new[] { 203, 683 }) Screw(x, y);
        Readout(81, 216, 330, 44, 5);
        Readout(528, 216, 144, 44, 5);
        Line(62, 277, W - 62, 277, 0x131516, 2);
        Line(62, 279, W - 62, 279, 0x5C5D5E);
        for (int i = 0; i < 11; i++)
        {
            int x = 763 + 11 * i;
            Box(x, 221, 5, 35, 2.5f, 0x6C6D6D);
            Box(x, 220, 5, 35, 2.5f, 0x0B0D0E);
        }
        Box(368, 291, 464, 382, 23, 0x131517);
        Gradient(371, 293, 458, 377, 21, 0xCFCECA, 0x474745, 0xABABA9);
        Box(374, 296, 452, 370, 19, 0x070A0B);
        Gradient(378, 300, 444, 362, 16, 0x0A0E0E, 0x010302, 0x010101);
        using var glass = SKShader.CreateLinearGradient(new(480, 301), new(520, 565),
            [Color(0x8B9C9F, 28), Color(0xB6C9C7, 7), Color(0x000000, 0)], [0, .7f, .705f], SKShaderTileMode.Clamp);
        Fill(White); p.Shader = glass;
        c.DrawRoundRect(SKRect.Create(379, 301, 442, 358), 16, 16, p);
    }

    void TunerPanel(TunerView view, Display d)
    {
        c.DrawBitmap(tunerCase, 0, StageTop);
        int ink = d.Hot == "tuning" ? Warm : Phosphor;
        Text(FactoryLabels.Tuning(view.Tuning), 100, 238, 17, ink, false, SKTextAlign.Left, digital, max: 248);
        Keycap(367, 221, 39, 35, d.Hot == "tuning");
        Icon("M -6 -3 L 0 3 L 6 -3", 387, 237, Print);
        Keycap(419, 217, 42, 42, d.Hot == "new-tuning");
        Icon("M -7 0 H 7 M 0 -7 V 7", 440, 237, Print);
        Keycap(479, 217, 43, 42, d.Hot == "a-minus");
        Keycap(677, 217, 44, 42, d.Hot == "a-plus");
        Text("−", 501, 236, 22, Print);
        Text(Locale.Format("tuner.reference", view.Reference), 600, 238, 17, d.Hot == "a-reset" ? Gold : Phosphor, face: digital);
        Text("+", 699, 236, 21, Print);
        Toggle(931, 238, view.Muted ? Locale.Get("tuner.muted") : Locale.Get("tuner.mute"), view.Muted, d.Hot == "mute", 15);
        if (view.Tuning == BassTuning.Chromatic)
        {
            ChromaticPanel(view.Notes[0], view.Reference);
            return;
        }
        int count = view.Tuning.Notes.Length;
        for (int i = 0; i < count; i++)
        {
            var (x, y) = StringCenter(count, i);
            var note = view.Notes[i];
            bool selected = i == view.Focus;
            int color = note.InTune ? 0x80E98B : note.Detected ? Gold : Dim;
            Readout(x - 136, y - 34, 272, 68, 6);
            Jewel(x - 119, y - 4, 4.5f, selected);
            Text(BassTuning.NoteName(view.Tuning.Notes[i]), x - 89, y - 4, 24, selected ? Gold : White, face: digital);
            Text(Locale.Format("tuner.hz", (note.Detected ? note.Hertz : BassTuning.Hz(view.Tuning.Notes[i], view.Reference))), x - 14, y - 5, 15, Phosphor, face: digital);
            Text(note.Detected ? Locale.Format("tuner.cents", note.Cents) : Locale.Get("tuner.noPitch"), x + 82, y - 5, 16, color, face: note.Detected ? digital : regular, fit: 93);
            Line(x - 110, y + 17, x + 110, y + 17, 0x3B3C3E, 2);
            Line(x, y + 13, x, y + 21, Dim);
            if (note.Detected) Ball(x + (float)Math.Clamp(note.Cents, -50, 50) * 2.2f, y + 17, 4, color);
        }
        LedTuner(view);
    }

    // The detector stores low to high. Show string 1 (the thinnest) first.
    static int DisplayRow(int count, int index) => count - 1 - index;

    static (float x, float y) StringCenter(int count, int index)
    {
        int row = DisplayRow(count, index);
        // Stagger the two sides so each string has a distinct height.
        return (row % 2 == 0 ? 205 : 995, 480 + 50 * (row - (count - 1) * .5f));
    }

    public static int StringAt(int count, double x, double y)
    {
        for (int i = 0; i < count; i++)
        {
            var center = StringCenter(count, i);
            if (Math.Abs(center.x - x) <= 136 && Math.Abs(center.y - y) <= 34) return i;
            if (x >= 400 && x <= 768 && Math.Abs(y - RowY(count, i, (float)x)) <= 12) return i;
        }
        return -1;
    }

    // Four by five LED glyphs. Accidentals use a separate, smaller matrix.
    static readonly Dictionary<char, string> Glyphs = new()
    {
        ['-'] = "00F00",
        ['A'] = "699F9",
        ['B'] = "E9E9E",
        ['C'] = "78887",
        ['D'] = "E999E",
        ['E'] = "F8E8F",
        ['F'] = "F8E88",
        ['G'] = "78B97",
        ['b'] = "88E9E",
        ['#'] = "5F5F5"
    };
    void Diode(float x, float y, float r, int color, bool square = false)
    {
        if (color != 0)
        {
            Ball(x, y, r * 2.45f, color, 16);
            Ball(x, y, r * 1.6f, color, 44);
        }
        int fill = color == 0 ? 0x151917 : color;
        if (square) Box(x - r, y - r, 2 * r, 2 * r, 1.4f, fill);
        else Ball(x, y, r, fill);
        if (color != 0) Ball(x, y, r * .65f, 0xFFFFAC, 76);
    }

    void Matrix(char letter, float x, float y, float step, bool lit)
    {
        string glyph = Glyphs[letter];
        for (int row = 0; row < 5; row++)
        {
            int bits = "0123456789ABCDEF".IndexOf(glyph[row]);
            for (int col = 0; col < 4; col++)
                Diode(x + col * step, y + row * step, .34f * step, (bits & (8 >> col)) != 0 ? (lit ? 0xFF580F : 0x713010) : 0, true);
        }
    }

    // Every row has the same cents scale and a fixed position in its
    // tuning. Missing strings leave gaps rather than shifting other rows.
    static float RowY(int count, int index, float x)
    {
        float offset = Math.Clamp((x - 600) / 152, -1, 1);
        return 391 + 26 * (DisplayRow(count, index) - (count - 1) * .5f) + 40 * offset * offset;
    }

    static int PitchColumn(Pitch pitch)
    {
        if (pitch.InTune) return 0;
        // Spread the remaining range over all eight LEDs on either side.
        double outside = Math.Abs(pitch.Cents) - Pitch.ToleranceCents;
        double step = (50 - Pitch.ToleranceCents) / 8;
        return Math.Sign(pitch.Cents) * (int)Math.Min(8, Math.Ceiling(outside / step));
    }

    void LedTuner(TunerView view)
    {
        int count = view.Tuning.Notes.Length;
        for (int i = 0; i < count; i++)
        {
            var pitch = view.Notes[i];
            string label = BassTuning.NoteName(view.Tuning.Notes[i]);
            Text(label, 418, RowY(count, i, 418), 14, i == view.Focus ? Gold : pitch.Detected ? White : Dim);
            LedRow(count, i, pitch);
        }
        NoteMatrix(BassTuning.NoteName(view.Tuning.Notes[view.Focus]), view.Notes[view.Focus].Detected);
    }

    void ChromaticPanel(Pitch pitch, int reference)
    {
        string name = pitch.Detected ? BassTuning.NoteName(BassTuning.NearestNote(pitch.Hertz, reference)) : "-";
        string status = !pitch.Detected ? Locale.Get("tuner.listening") :
            pitch.InTune ? Locale.Get("tuner.inTune") :
            pitch.Cents < 0 ? Locale.Get("tuner.flat") : Locale.Get("tuner.sharp");
        int color = pitch.InTune ? 0x80E98B : pitch.Detected ? Gold : Dim;

        Readout(69, 442, 272, 76, 6);
        Readout(859, 442, 272, 76, 6);
        Text(name, 122, 480, 35, pitch.Detected ? White : Dim, face: digital);
        Text(pitch.Detected ? Locale.Format("tuner.hz", pitch.Hertz) : Locale.Get("tuner.noPitch"),
            246, 480, 24, Phosphor, face: pitch.Detected ? digital : regular);
        Text(status, 926, 480, 19, color, face: digital, max: 112, fit: 112);
        Text(pitch.Detected ? Locale.Format("tuner.cents", pitch.Cents) : Locale.Get("tuner.noPitch"),
            1054, 480, 23, color, face: pitch.Detected ? digital : regular);
        LedRow(1, 0, pitch);
        NoteMatrix(name, pitch.Detected);
    }

    void LedRow(int count, int i, Pitch pitch)
    {
        const int green = 0x27FF17, red = 0xFF4022;
        int column = pitch.Detected ? PitchColumn(pitch) : 0;
        for (int col = -8; col <= 8; col++)
        {
            float x = 600 + 19 * col;
            float y = RowY(count, i, x);
            bool lit = pitch.Detected && col == column;
            if (col == 0 && !lit) Ball(x, y, 6, 0x343C36);
            else Diode(x, y, 6, lit ? pitch.InTune ? green : red : 0, lit);
        }
    }

    void NoteMatrix(string name, bool detected)
    {
        bool accidental = name.Length == 3;
        Matrix(name[0], accidental ? 548 : 573, 539, 18, detected);
        if (accidental) Matrix(name[1], 626, 530, 10, detected);
    }
}
