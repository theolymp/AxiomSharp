#nullable enable
namespace AxiomSharp.Logic;

/// <summary>A hardware description language of the exports.</summary>
public enum HdlLanguage
{
    /// <summary>Verilog (IEEE 1364-2001 constructs).</summary>
    Verilog,

    /// <summary>VHDL; the test benches need VHDL-2008.</summary>
    Vhdl,
}

/// <summary>Generated text together with the identifiers it uses for the names of the model.</summary>
/// <param name="Code">The text.</param>
/// <param name="Names">For every name of the model the identifier in <paramref name="Code"/>.</param>
public sealed record ExportedCode(string Code, ImmutableDictionary<string, string> Names)
{
    /// <summary>The text.</summary>
    public override string ToString() => Code;
}

/// <summary>
/// Turns arbitrary names into identifiers of a hardware description language: characters other than ASCII letters, digits and
/// underscores become underscores, reserved words and names that do not start with a letter are changed, and names that would
/// coincide get a number. VHDL does not distinguish upper and lower case, so there <c>A</c> and <c>a</c> coincide.
/// </summary>
public sealed class HdlNames
{
    // keywords of Verilog-2001, SystemVerilog and Verilog-AMS (simulators often run in the newer modes)
    private static readonly string VerilogWords = """
        abs absdelay ac_stim accept_on acos acosh alias aliasparam always always_comb always_ff always_latch analog analysis and asin
        asinh assert assign assume atan atan2 atanh automatic before begin bind bins binsof bit branch break buf bufif0 bufif1 byte
        case casex casez cell chandle checker class clocking cmos config connect connectmodule connectrules const constraint context
        continue continuous cos cosh cover covergroup coverpoint cross ddt ddx deassign default defparam design disable discipline
        discrete dist do driver_update edge electrical else end endcase endchecker endclass endclocking endconfig endconnectrules
        enddiscipline endfunction endgenerate endgroup endinterface endmodule endnature endpackage endparamset endprimitive
        endprogram endproperty endsequence endspecify endtable endtask enum event eventually exclude exp expect export extends extern
        final first_match flicker_noise flow for force foreach forever fork forkjoin from function generate genvar global ground
        highz0 highz1 hypot idt idtmod if iff ifnone ignore_bins illegal_bins implements implies import incdir include inf initial
        inout input inside instance int integer interconnect interface intersect join join_any join_none laplace_nd laplace_np
        laplace_zd laplace_zp large last_crossing let liblist library limexp ln local localparam log logic longint macromodule
        matches max medium min modport module nand nature negedge net_resolution nettype new nexttime nmos nor noise_table
        noshowcancelled not notif0 notif1 null or output package packed paramset parameter pmos posedge potential pow primitive
        priority program property protected pull0 pull1 pulldown pullup pulsestyle_ondetect pulsestyle_onevent pure rand randc
        randcase randsequence rcmos real realtime ref reg reject_on release repeat restrict return rnmos rpmos rtran rtranif0
        rtranif1 s_always s_eventually s_nexttime s_until s_until_with scalared sequence shortint shortreal showcancelled signed sin
        sinh slew small soft solve specify specparam split sqrt static string strong strong0 strong1 struct super supply0 supply1
        sync_accept_on sync_reject_on table tagged tan tanh task this throughout time timeprecision timer timeunit tran tranif0
        tranif1 transition tri tri0 tri1 triand trior trireg type typedef union unique unique0 units unsigned until until_with
        untyped use uwire var vectored virtual void wait wait_order wand weak weak0 weak1 while white_noise wildcard wire with within
        wor wreal xnor xor zi_nd zi_np zi_zd zi_zp
        """;

    // reserved words of VHDL-2008 and the predefined names that the generated text relies on
    private static readonly string VhdlWords = """
        abs access after alias all and architecture array assert assume assume_guarantee attribute begin bit bit_vector block
        body boolean buffer bus case character component configuration constant context cover default disconnect downto else elsif
        end entity env error exit fairness failure false file finish for force function generate generic group guarded ieee if
        impure in inertial inout integer is label library linkage literal loop map mod nand natural new next nor not note now
        null numeric_std of on open or others out package parameter port positive postponed procedure process property protected
        pure range record register reject release rem report resize restrict restrict_guarantee return rising_edge rol ror rtl
        select sequence severity shared shift_left shift_right signal signed sla sll sra srl std std_logic std_logic_1164
        std_logic_vector stop strong subtype then time to to_signed to_unsigned transport true type unaffected units unsigned
        until use variable vmode vprop vunit wait warning when while with work xnor xor
        """;

    private static readonly HashSet<string> Verilog = Words(VerilogWords, StringComparer.Ordinal);
    private static readonly HashSet<string> Vhdl = Words(VhdlWords, StringComparer.OrdinalIgnoreCase);

    private readonly HdlLanguage _language;
    private readonly HashSet<string> _taken;
    private readonly Dictionary<string, string> _map = new(StringComparer.Ordinal);

    /// <summary>Names of one design in the given language.</summary>
    public HdlNames(HdlLanguage language)
    {
        _language = language;
        _taken = new(language == HdlLanguage.Vhdl ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    }

    /// <summary>For every declared name its identifier.</summary>
    public ImmutableDictionary<string, string> Map => _map.ToImmutableDictionary(StringComparer.Ordinal);

    /// <summary>The identifier of a declared name.</summary>
    public string this[string name] => _map[name];

    /// <summary>
    /// Declares names of the model. Names that are identifiers already keep their spelling, the others are changed around them.
    /// A name that has been declared before keeps its identifier.
    /// </summary>
    public void Declare(params IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var list = names.ToList();
        foreach (var name in list.OrderBy(n => Legal(n) == n ? 0 : 1))
        {
            if (!_map.ContainsKey(name))
            {
                _map.Add(name, Fresh(name));
            }
        }
    }

    /// <summary>A new identifier close to <paramref name="wanted"/> that no other declaration uses.</summary>
    public string Fresh(string wanted)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(wanted);
        var legal = Legal(wanted);
        var result = legal;
        for (int i = 2; !_taken.Add(result); i++)
        {
            result = $"{legal}_{i}";
        }

        return result;
    }

    /// <summary>The names whose identifier differs, one comment line each, for the head of a file.</summary>
    public IEnumerable<string> Renamed(string comment) => _map.Where(p => p.Key != p.Value).OrderBy(p => p.Value, StringComparer.Ordinal)
        .Select(p => $"{comment} name {string.Concat(p.Key.Select(c => char.IsControl(c) ? ' ' : c))} is written {p.Value}");

    private string Legal(string name)
    {
        var text = string.Concat(name.Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c : '_'));
        if (_language == HdlLanguage.Vhdl)
        {
            // no doubled and no final underscore
            text = string.Join('_', text.Split('_', StringSplitOptions.RemoveEmptyEntries));
        }

        if (text.Length == 0 || !char.IsAsciiLetter(text[0]))
        {
            text = text.Trim('_').Length == 0 ? "n" : "n_" + text.TrimStart('_');
        }

        return (_language == HdlLanguage.Vhdl ? Vhdl : Verilog).Contains(text) ? text + "_x" : text;
    }

    private static HashSet<string> Words(string text, StringComparer comparer) =>
        new(text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), comparer);
}
