using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using MrvTr.Domain;

namespace MrvTr.Api.MonitoringPlanXml;

/// <summary>Doğrulama günlüğü satırı (THETIS "log file"): ERROR gönderimi engeller, WARNING engellemez.</summary>
public sealed record MpXmlLogEntry(string Level, int? Plan, string? Imo, int? Line, string Message);

/// <summary>Dosyadaki tek izleme planı: plan bölümleri + ölçüm ekipmanı + emisyon kaynakları.</summary>
public sealed class MpXmlPlan
{
    public int Index { get; init; }
    public int? Line { get; init; }
    public string Imo { get; set; } = "";
    public string ShipName { get; set; } = "";
    public JsonObject Sections { get; } = new();
    public List<MeasurementEquipment> Equipment { get; } = [];
    public List<EmissionSource> Sources { get; } = [];
}

/// <summary>
/// "Upload data in bulk › Monitoring Plan" XML dosyasının TEKNİK doğrulaması (THETIS C16): zorunlu alanlar var mı,
/// biçim ve kodlar doğru mu. İçerik değerlendirmesi yapılmaz. DTD / dış varlık çözümleme kapalıdır (XXE yok).
/// Alan adları ve kodlar: frontend/public/downloads/mrv-mp-xml-codes.txt, örnek: mrv-mp-xml-sample.xml.
/// </summary>
public static class MpXmlParser
{
    public const int MaxPlans = 25;
    public const int MaxChars = 5_000_000;

    public static readonly IReadOnlyDictionary<string, string> Countries = new Dictionary<string, string>
    {
        ["TR"] = "Türkiye", ["MT"] = "Malta", ["PT"] = "Portugal", ["GR"] = "Greece", ["CY"] = "Cyprus", ["DE"] = "Germany",
        ["NL"] = "Netherlands", ["IT"] = "Italy", ["ES"] = "Spain", ["FR"] = "France", ["BE"] = "Belgium", ["DK"] = "Denmark",
        ["NO"] = "Norway", ["GB"] = "United Kingdom", ["LR"] = "Liberia", ["MH"] = "Marshall Islands", ["PA"] = "Panama",
        ["SG"] = "Singapore", ["HK"] = "Hong Kong", ["BS"] = "Bahamas", ["AW"] = "Aruba (NL)", ["KY"] = "Cayman Islands, UK",
    };
    public static readonly IReadOnlyDictionary<string, string> ShipTypes = new Dictionary<string, string>
    {
        ["BULK_CARRIER"] = "Bulk carrier", ["CHEMICAL_TANKER"] = "Chemical tanker", ["COMBINATION_CARRIER"] = "Combination carrier",
        ["CONTAINER_SHIP"] = "Container ship", ["CONTAINER_RORO"] = "Container/ro-ro cargo ship", ["GAS_CARRIER"] = "Gas carrier",
        ["GENERAL_CARGO"] = "General cargo ship", ["LNG_CARRIER"] = "LNG carrier", ["OIL_TANKER"] = "Oil tanker",
        ["OTHER"] = "Other ship types", ["PASSENGER_SHIP"] = "Passenger ship", ["REEFER"] = "Refrigerated cargo carrier",
        ["ROPAX"] = "Ro-pax ship", ["RORO"] = "Ro-ro ship", ["VEHICLE_CARRIER"] = "Vehicle carrier",
    };
    public static readonly IReadOnlyDictionary<string, string> Fuels = new Dictionary<string, string>
    {
        ["MDO"] = "Diesel oil (MDO)", ["ETHANOL"] = "Ethanol (ETHANOL)", ["MGO"] = "Gas oil (MGO)", ["HFO"] = "Heavy fuel oil (HFO)",
        ["LFO"] = "Light fuel oil (LFO)", ["LNG"] = "Liquefied natural gas (LNG)", ["LPG_BUTANE"] = "Liquefied petroleum gas (Butane) (LPG_BUTANE)",
        ["LPG_PROPANE"] = "Liquefied petroleum gas (Propane) (LPG_PROPANE)", ["METHANOL"] = "Methanol (METHANOL)", ["OTHER"] = "Other (OTHER)",
    };
    /// <summary>MEPC.245(66) varsayılan CO₂ emisyon faktörleri [t-CO₂/t-Fuel].</summary>
    public static readonly IReadOnlyDictionary<string, decimal> DefaultFactors = new Dictionary<string, decimal>
    {
        ["MDO"] = 3.206m, ["MGO"] = 3.206m, ["LFO"] = 3.151m, ["HFO"] = 3.114m, ["LNG"] = 2.750m,
        ["LPG_BUTANE"] = 3.030m, ["LPG_PROPANE"] = 3.000m, ["METHANOL"] = 1.375m, ["ETHANOL"] = 1.913m,
    };
    public static readonly IReadOnlyDictionary<string, string> SourceTypes = new Dictionary<string, string>
    {
        ["MAIN_ENGINE"] = "Main engine", ["AUX_ENGINE"] = "Auxiliary engine", ["BOILER"] = "Boiler",
        ["GAS_TURBINE"] = "Gas turbine", ["INERT_GAS_GENERATOR"] = "Inert gas generator", ["OTHER"] = "Other",
    };
    public static readonly IReadOnlyDictionary<string, string> Methods = new Dictionary<string, string>
    {
        ["A"] = "Method A: BDN and period stock takes of fuel tanks", ["B"] = "Method B: Bunker fuel tank monitoring on-board",
        ["C"] = "Method C: Flow meters for applicable combustion processes", ["D"] = "Method D: Direct CO2 emissions measurement",
    };
    public static readonly IReadOnlyDictionary<string, string> UncertaintyBases = new Dictionary<string, string>
    {
        ["DEFAULT"] = "Default values", ["SHIP_SPECIFIC"] = "Ship specific estimate",
    };
    public static readonly IReadOnlyDictionary<string, string> AppliedTo = new Dictionary<string, string>
    {
        ["EMISSION_SOURCES"] = "Emission Sources", ["EXHAUST_GAS_DUCT"] = "Exhaust gas duct", ["FUEL_LINE"] = "Fuel line",
        ["OTHER"] = "Other", ["TANKS"] = "Tanks",
    };
    public static readonly IReadOnlyDictionary<string, string> TankDensity = new Dictionary<string, string>
    {
        ["FUEL_SUPPLIER"] = "Fuel supplier", ["LAB_TEST"] = "Laboratory test", ["MEASUREMENT_SYSTEMS"] = "Measurement systems",
    };
    public static readonly IReadOnlyDictionary<string, string> FuelDensity = new Dictionary<string, string>
    {
        ["FUEL_SUPPLIER"] = "Fuel supplier", ["LAB_TEST"] = "Laboratory test", ["MEASUREMENT_SYSTEMS"] = "On-board measurement systems",
    };
    public static readonly IReadOnlyDictionary<string, string> FuelOrigins = new Dictionary<string, string>
    {
        ["FOSSIL"] = "Fossil fuel", ["FOSSIL_OIL"] = "Fossil oil fuel", ["NON_FOSSIL"] = "Non-fossil fuel",
    };
    public static readonly IReadOnlyDictionary<string, string> FactorReferences = new Dictionary<string, string>
    {
        ["DEFAULT"] = "Default (MEPC.245(66))", ["USER"] = "Defined by user",
    };

    // Prosedür blokları: satır öğeleri (plan bölümündeki dizi sırası)
    private static readonly string[] StdRows = ["Title", "Reference", "Version", "Description", "Responsible", "Location", "ITSystem"];
    private static readonly string[] ActRows = ["Title", "Reference", "Version", "Description", "Responsible", "FormulaeAndDataSources", "Location", "ITSystem"];
    private static readonly string[] CargoRows = ["Title", "Reference", "Version", "Description", "UnitOfCargo", "Responsible", "FormulaeAndDataSources", "Location", "ITSystem"];
    private static readonly string[] GapRows = ["Title", "Formulae", "Description", "Responsible", "DataSources", "Location", "ITSystem"];
    private static readonly string[] ExemptRows = ["MinimumVoyages", "AllVoyagesStartOrEndInMemberState", "ExemptionConditionsFulfilled"];

    /// <summary>Procedure code → (plan bölüm anahtarı, satır öğeleri). MEAS_* "procedures" dizisinin 0/1. elemanıdır.</summary>
    public static readonly IReadOnlyDictionary<string, (string Key, string[] Rows)> Procedures = new Dictionary<string, (string, string[])>
    {
        ["MEAS_RECORDING"] = ("procedures#0", StdRows), ["MEAS_QA"] = ("procedures#1", StdRows),
        ["SRC_UPDATE"] = ("srcProc", StdRows),
        ["FC_BUNKER"] = ("fcProcedure", StdRows), ["FC_CROSSCHECK"] = ("fcCross", StdRows),
        ["FC_DIFFERENTIATED"] = ("fcDiff", StdRows), ["FC_DATA_GAPS"] = ("fcGaps", StdRows),
        ["NAV_EXEMPTION"] = ("navExempt", ExemptRows), ["NAV_VOYAGES"] = ("navVoyages", ActRows),
        ["NAV_DISTANCE"] = ("navDistance", ActRows), ["NAV_TIME"] = ("navTime", ActRows),
        ["NAV_GAP_DISTANCE"] = ("navGapDist", GapRows), ["NAV_GAP_TIME"] = ("navGapTime", GapRows),
        ["CARGO"] = ("cargoAmount", CargoRows), ["CARGO_GAP"] = ("cargoGap", GapRows),
        ["QA_IT"] = ("qaProc", StdRows), ["INTERNAL_REVIEW"] = ("reviewProc", StdRows), ["CORRECTIONS"] = ("correctProc", StdRows),
        ["OUTSOURCED"] = ("outsourceProc", StdRows), ["DOCUMENTATION"] = ("docProc", StdRows), ["FURTHER_INFO"] = ("furtherProc", StdRows),
    };

    private static readonly (string El, string Key)[] ShipFields =
        [("IMO", "imo"), ("Name", "name"), ("ShipType", "type"), ("Flag", "flag"), ("GrossTonnage", "gt"), ("PortOfRegistry", "registry"),
         ("Deadweight", "dwt"), ("HomePort", "home"), ("IceClass", "ice"), ("ClassificationSociety", "classSoc"),
         ("TechnicalEfficiency", "eff"), ("OtherCharacteristics", "other")];
    private static readonly (string El, string Key)[] OwnerFields =
        [("Number", "number"), ("Name", "name"), ("TaxNumber", "tax"), ("ContactPerson", "contact"), ("Email", "email"), ("Telephone", "phone"),
         ("Address", "address"), ("City", "city"), ("Country", "country"), ("PrincipalPlaceOfBusiness", "ppb")];
    private static readonly (string El, string Key)[] CompanyFields =
        [("Nature", "nature"), ("Number", "number"), ("Name", "name"), ("PrincipalPlaceOfBusiness", "ppb"), ("Address", "address"),
         ("City", "city"), ("Country", "country"), ("CountryOfRegistration", "registration")];
    private static readonly (string El, string Key)[] ContactFields =
        [("Name", "name"), ("Title", "title"), ("JobTitle", "jobTitle"), ("Address", "address"), ("Email", "email"), ("Telephone", "phone")];

    public static (List<MpXmlPlan> Plans, List<MpXmlLogEntry> Log) Parse(string content)
    {
        var plans = new List<MpXmlPlan>();
        var log = new List<MpXmlLogEntry>();
        XDocument doc;
        try
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxChars,
                IgnoreComments = true, IgnoreProcessingInstructions = true,
            };
            using var reader = XmlReader.Create(new StringReader(content), settings);
            doc = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException e)
        {
            log.Add(new("ERROR", null, null, e.LineNumber > 0 ? e.LineNumber : null, $"The file is not a well-formed XML document: {e.Message}"));
            return (plans, log);
        }
        var root = doc.Root!;
        if (root.Name.LocalName != "MonitoringPlans")
        {
            log.Add(new("ERROR", null, null, LineOf(root), $"The root element must be <MonitoringPlans> (found <{root.Name.LocalName}>)."));
            return (plans, log);
        }
        var items = root.Elements().Where(e => e.Name.LocalName == "MonitoringPlan").ToList();
        if (items.Count == 0) { log.Add(new("ERROR", null, null, LineOf(root), "The file contains no <MonitoringPlan>.")); return (plans, log); }
        if (items.Count > MaxPlans)
        {
            log.Add(new("ERROR", null, null, LineOf(root), $"The file contains {items.Count} monitoring plans; a file can hold up to {MaxPlans} monitoring plans."));
            return (plans, log);
        }
        for (var i = 0; i < items.Count; i++) plans.Add(ParsePlan(items[i], i + 1, log));
        return (plans, log);
    }

    private static int? LineOf(XObject x) => x is IXmlLineInfo li && li.HasLineInfo() ? li.LineNumber : null;
    private static XElement? Child(XElement? parent, string name) => parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
    private static IEnumerable<XElement> Children(XElement? parent, string name) =>
        parent?.Elements().Where(e => e.Name.LocalName == name) ?? [];

    private sealed class Ctx(MpXmlPlan plan, List<MpXmlLogEntry> log)
    {
        public void Error(XObject? at, string message) => log.Add(new("ERROR", plan.Index, plan.Imo.Length > 0 ? plan.Imo : null, at is null ? plan.Line : LineOf(at), message));
        public void Warn(XObject? at, string message) => log.Add(new("WARNING", plan.Index, plan.Imo.Length > 0 ? plan.Imo : null, at is null ? plan.Line : LineOf(at), message));

        public string Text(XElement? parent, string name, string path, bool required = false, int max = 2000)
        {
            var el = Child(parent, name);
            var value = el?.Value.Trim() ?? "";
            if (required && value.Length == 0) { Error(el ?? (XObject?)parent, $"Mandatory field {path} is missing."); return ""; }
            if (value.Length > max) { Error(el, $"Field {path} exceeds the maximum length of {max} characters."); return value[..max]; }
            return value;
        }

        public string Code(XElement? parent, string name, string path, IReadOnlyDictionary<string, string> codes, bool required = false)
        {
            var el = Child(parent, name);
            var raw = el?.Value.Trim() ?? "";
            if (raw.Length == 0) { if (required) Error(el ?? (XObject?)parent, $"Mandatory field {path} is missing."); return ""; }
            if (codes.TryGetValue(raw.ToUpperInvariant(), out var label)) return label;
            Error(el, $"Invalid code '{raw}' in field {path}.");
            return "";
        }

        public List<(string Code, string Label)> Codes(XElement? parent, string name, string path, IReadOnlyDictionary<string, string> codes, bool required = false)
        {
            var list = new List<(string, string)>();
            foreach (var el in Children(parent, name))
            {
                var raw = el.Value.Trim().ToUpperInvariant();
                if (codes.TryGetValue(raw, out var label)) { if (!list.Any(x => x.Item1 == raw)) list.Add((raw, label)); }
                else Error(el, $"Invalid code '{el.Value.Trim()}' in field {path}.");
            }
            if (required && list.Count == 0 && !Children(parent, name).Any()) Error(parent, $"Mandatory field {path} is missing.");
            return list;
        }

        public decimal? Number(XElement? parent, string name, string path, decimal min, decimal max, bool required = false)
        {
            var el = Child(parent, name);
            var raw = el?.Value.Trim() ?? "";
            if (raw.Length == 0) { if (required) Error(el ?? (XObject?)parent, $"Mandatory field {path} is missing."); return null; }
            if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            { Error(el, $"Field {path} must be a number (use '.' as decimal separator)."); return null; }
            if (n < min || n > max) { Error(el, $"Field {path} must be between {min.ToString(CultureInfo.InvariantCulture)} and {max.ToString(CultureInfo.InvariantCulture)}."); return null; }
            return n;
        }
    }

    private static MpXmlPlan ParsePlan(XElement x, int index, List<MpXmlLogEntry> log)
    {
        var plan = new MpXmlPlan { Index = index, Line = LineOf(x) };
        var c = new Ctx(plan, log);

        // --- Ship (zorunlu: IMO, Name, ShipType, Flag) ---
        var ship = Child(x, "Ship");
        if (ship is null) c.Error(x, "Mandatory section Ship is missing.");
        var imo = c.Text(ship, "IMO", "Ship/IMO", required: true, max: 20);
        if (imo.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(imo, "^[0-9]{7}$"))
            c.Error(Child(ship, "IMO"), $"Field Ship/IMO must be a 7-digit IMO number (found '{imo}').");
        plan.Imo = imo;
        var s = new JsonObject();
        foreach (var (el, key) in ShipFields)
        {
            string value = el switch
            {
                "Name" => c.Text(ship, el, "Ship/Name", required: true, max: 200),
                "ShipType" => c.Code(ship, el, "Ship/ShipType", ShipTypes, required: true),
                "Flag" => c.Code(ship, el, "Ship/Flag", Countries, required: true),
                "IMO" => imo,
                "GrossTonnage" or "Deadweight" => c.Number(ship, el, $"Ship/{el}", 0, 10_000_000)?.ToString(CultureInfo.InvariantCulture) ?? "",
                _ => c.Text(ship, el, $"Ship/{el}"),
            };
            s[key] = value;
        }
        plan.ShipName = s["name"]!.GetValue<string>();
        plan.Sections["ship"] = s;
        plan.Sections["owner"] = Fields(c, Child(x, "Owner"), "Owner", OwnerFields, countryKeys: ["Country"]);
        plan.Sections["company"] = Fields(c, Child(x, "Company"), "Company", CompanyFields, countryKeys: ["Country", "CountryOfRegistration"]);
        plan.Sections["contact"] = Fields(c, Child(x, "ContactPerson"), "ContactPerson", ContactFields, countryKeys: []);

        // --- Measuring equipment ---
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        foreach (var (eq, i) in Children(Child(x, "MeasuringEquipment"), "Equipment").Select((e, i) => (e, i)))
        {
            var path = $"MeasuringEquipment/Equipment[{i + 1}]";
            var name = c.Text(eq, "Name", $"{path}/Name", required: true, max: 200);
            if (name.Length > 0 && !names.Add(name)) c.Error(Child(eq, "Name"), $"Measuring equipment '{name}' is defined more than once.");
            var applied = c.Codes(eq, "AppliedTo", $"{path}/AppliedTo", AppliedTo, required: true);
            var other = c.Text(eq, "Other", $"{path}/Other", max: 150);
            if (applied.Any(a => a.Code == "OTHER") && other.Length == 0) c.Error(eq, $"Field {path}/Other is mandatory when AppliedTo is OTHER.");
            var appliedText = string.Join(", ", applied.Select(a => a.Code == "OTHER" ? $"Other ({other})" : a.Label));
            if (appliedText.Length > 200) c.Error(eq, $"Field {path}/AppliedTo exceeds the maximum length of 200 characters.");
            plan.Equipment.Add(new MeasurementEquipment
            {
                Name = name, AppliedTo = appliedText.Length > 200 ? appliedText[..200] : appliedText,
                TechnicalDescription = c.Text(eq, "TechnicalDescription", $"{path}/TechnicalDescription"), CreatedAt = now.AddMilliseconds(i),
            });
        }

        // --- CO₂ emission sources ---
        foreach (var (src, i) in Children(Child(x, "EmissionSources"), "EmissionSource").Select((e, i) => (e, i)))
        {
            var path = $"EmissionSources/EmissionSource[{i + 1}]";
            var type = c.Code(src, "SourceType", $"{path}/SourceType", SourceTypes, required: true);
            var name = c.Text(src, "Name", $"{path}/Name", required: true, max: 200);
            var idNo = c.Text(src, "IdentificationNumber", $"{path}/IdentificationNumber", max: 100);
            var fuels = c.Codes(src, "FuelType", $"{path}/FuelType", Fuels, required: true);
            var methods = c.Codes(src, "MonitoringMethod", $"{path}/MonitoringMethod", Methods, required: true);
            var equipment = EquipmentRefs(c, src, path, names);
            var methodText = string.Join(", ", methods.Select(m => m.Label));
            if (methodText.Length > 200) c.Error(src, $"Field {path}/MonitoringMethod: too many methods (maximum length 200 characters).");
            var ident = name.Length > 0 ? $"{name}{(idNo.Length > 0 ? $" ({idNo})" : "")}" : idNo;
            plan.Sources.Add(new EmissionSource
            {
                Number = (i + 1).ToString(CultureInfo.InvariantCulture), SourceType = type, Name = name, IdentificationNumber = idNo,
                Identification = ident.Length > 200 ? ident[..200] : ident,
                RatingPower = c.Number(src, "RatingPower", $"{path}/RatingPower", 0, 1_000_000),
                Sfoc = c.Number(src, "Sfoc", $"{path}/Sfoc", 0, 10_000),
                InstallYear = (int?)c.Number(src, "InstallYear", $"{path}/InstallYear", 1900, 2100),
                FuelTypes = string.Join(", ", fuels.Select(f => f.Label)),
                MonitoringMethod = methodText.Length > 200 ? methodText[..200] : methodText,
                EquipmentDescription = Clip(string.Join("; ", equipment), 1000),
                UncertaintyBasis = c.Code(src, "UncertaintyBasis", $"{path}/UncertaintyBasis", UncertaintyBases, required: true),
                Uncertainty = c.Number(src, "Uncertainty", $"{path}/Uncertainty", 0, 100, required: true)?.ToString(CultureInfo.InvariantCulture) ?? "",
                TechnicalDescription = c.Text(src, "TechnicalDescription", $"{path}/TechnicalDescription"),
                CreatedAt = now.AddMilliseconds(i),
            });
        }

        // --- Fuel tanks ---
        var tanks = new JsonArray();
        foreach (var (tk, i) in Children(Child(x, "FuelTanks"), "FuelTank").Select((e, i) => (e, i)))
        {
            var path = $"FuelTanks/FuelTank[{i + 1}]";
            tanks.Add(new JsonObject
            {
                ["number"] = (i + 1).ToString(CultureInfo.InvariantCulture),
                ["identification"] = c.Text(tk, "Identification", $"{path}/Identification", required: true, max: 200),
                ["technicalDescription"] = c.Text(tk, "TechnicalDescription", $"{path}/TechnicalDescription"),
                ["fuelTypes"] = string.Join(", ", c.Codes(tk, "FuelType", $"{path}/FuelType", Fuels, required: true).Select(f => f.Label)),
                ["monitoringMethod"] = string.Join(", ", c.Codes(tk, "MonitoringMethod", $"{path}/MonitoringMethod", Methods).Select(m => m.Label)),
                ["equipment"] = string.Join("; ", EquipmentRefs(c, tk, path, names)),
                ["uncertaintyBasis"] = c.Code(tk, "UncertaintyBasis", $"{path}/UncertaintyBasis", UncertaintyBases, required: true),
                ["uncertainty"] = c.Number(tk, "Uncertainty", $"{path}/Uncertainty", 0, 100, required: true)?.ToString(CultureInfo.InvariantCulture) ?? "",
                ["density"] = string.Join(", ", c.Codes(tk, "DensityMethod", $"{path}/DensityMethod", TankDensity).Select(d => d.Label)),
            });
        }
        if (tanks.Count > 0) plan.Sections["tanks"] = tanks;

        // --- Fuel types and emission factors ---
        var fuelTypes = new JsonArray();
        var seen = new HashSet<string>();
        foreach (var (ft, i) in Children(Child(x, "FuelTypesAndEmissionFactors"), "FuelTypeEF").Select((e, i) => (e, i)))
        {
            var path = $"FuelTypesAndEmissionFactors/FuelTypeEF[{i + 1}]";
            var origin = c.Code(ft, "Origin", $"{path}/Origin", FuelOrigins, required: true);
            var code = (Child(ft, "FuelType")?.Value.Trim() ?? "").ToUpperInvariant();
            var type = c.Code(ft, "FuelType", $"{path}/FuelType", Fuels, required: true);
            var other = c.Text(ft, "OtherName", $"{path}/OtherName", max: 200);
            if (code == "OTHER" && other.Length == 0) c.Error(ft, $"Field {path}/OtherName is mandatory when FuelType is OTHER.");
            var reference = c.Code(ft, "Reference", $"{path}/Reference", FactorReferences, required: true);
            var userDefined = (Child(ft, "Reference")?.Value.Trim() ?? "").Equals("USER", StringComparison.OrdinalIgnoreCase);
            var factor = c.Number(ft, "Factor", $"{path}/Factor", 0, 10, required: userDefined);
            if (!userDefined && reference.Length > 0)
            {
                if (DefaultFactors.TryGetValue(code, out var def)) factor = def;
                else if (type.Length > 0) c.Error(ft, $"Fuel type {code} has no default emission factor; use Reference USER and give Factor.");
            }
            var methodology = c.Text(ft, "Methodology", $"{path}/Methodology");
            if (userDefined && methodology.Length == 0) c.Error(ft, $"Field {path}/Methodology is mandatory when Reference is USER.");
            if (type.Length > 0 && !seen.Add($"{origin}|{(code == "OTHER" ? other : type)}"))
                c.Error(ft, $"Fuel type {(code == "OTHER" ? other : type)} ({origin}) is defined more than once.");
            fuelTypes.Add(new JsonObject
            {
                ["origin"] = origin, ["type"] = type, ["other"] = other, ["reference"] = reference,
                ["factor"] = factor?.ToString(CultureInfo.InvariantCulture) ?? "", ["methodology"] = methodology,
                ["density"] = string.Join(", ", c.Codes(ft, "DensityMethod", $"{path}/DensityMethod", FuelDensity).Select(d => d.Label)),
            });
        }
        if (fuelTypes.Count > 0) plan.Sections["fuelTypes"] = fuelTypes;

        // --- Procedures ---
        var meas = new JsonArray { Empty(StdRows.Length), Empty(StdRows.Length) };
        var measSet = false;
        var codes = new HashSet<string>();
        foreach (var pr in Children(Child(x, "Procedures"), "Procedure"))
        {
            var code = (pr.Attribute("code")?.Value ?? "").Trim().ToUpperInvariant();
            if (!Procedures.TryGetValue(code, out var def)) { c.Error(pr, $"Invalid procedure code '{pr.Attribute("code")?.Value}'."); continue; }
            if (!codes.Add(code)) { c.Error(pr, $"Procedure {code} is defined more than once."); continue; }
            var values = new JsonArray(def.Rows.Select(r => (JsonNode?)JsonValue.Create(c.Text(pr, r, $"Procedure[{code}]/{r}"))).ToArray());
            foreach (var unknown in pr.Elements().Where(e => !def.Rows.Contains(e.Name.LocalName)))
                c.Warn(unknown, $"Element <{unknown.Name.LocalName}> is not part of procedure {code} and was ignored.");
            if (def.Key.StartsWith("procedures#", StringComparison.Ordinal)) { meas[int.Parse(def.Key[^1..], CultureInfo.InvariantCulture)] = values; measSet = true; }
            else plan.Sections[def.Key] = values;
        }
        if (measSet) plan.Sections["procedures"] = meas;

        // Tanımsız üst düzey öğeler → uyarı
        string[] known = ["Ship", "Owner", "Company", "ContactPerson", "MeasuringEquipment", "EmissionSources", "FuelTanks", "FuelTypesAndEmissionFactors", "Procedures"];
        foreach (var unknown in x.Elements().Where(e => !known.Contains(e.Name.LocalName)))
            c.Warn(unknown, $"Element <{unknown.Name.LocalName}> is not recognised and was ignored.");
        return plan;
    }

    private static JsonArray Empty(int n) => new(Enumerable.Range(0, n).Select(_ => (JsonNode?)JsonValue.Create("")).ToArray());
    private static string Clip(string v, int max) => v.Length > max ? v[..max] : v;

    private static List<string> EquipmentRefs(Ctx c, XElement parent, string path, HashSet<string> names)
    {
        var list = new List<string>();
        foreach (var el in Children(parent, "MeasuringEquipment"))
        {
            var name = el.Value.Trim();
            if (name.Length == 0) continue;
            if (!names.Contains(name)) c.Error(el, $"Measuring equipment '{name}' in {path} is not defined in section MeasuringEquipment.");
            else if (!list.Contains(name, StringComparer.OrdinalIgnoreCase)) list.Add(name);
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    private static JsonObject Fields(Ctx c, XElement? section, string name, (string El, string Key)[] fields, string[] countryKeys)
    {
        var o = new JsonObject();
        foreach (var (el, key) in fields)
            o[key] = countryKeys.Contains(el) ? c.Code(section, el, $"{name}/{el}", Countries) : c.Text(section, el, $"{name}/{el}", max: 500);
        return o;
    }
}
