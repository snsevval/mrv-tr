using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using MrvTr.Domain;

namespace MrvTr.Api.MonitoringPlanXml;

/// <summary>Log satırı (THETIS "Log file"): "5003734: ship -> monitoringPlanShip.flag: Please enter a value".</summary>
public sealed record MpXmlLogEntry(string Level, string? Imo, int? Line, string Message);

/// <summary>Dosyadaki tek izleme planı: plan bölümleri + ölçüm ekipmanı + emisyon kaynakları.</summary>
public sealed class MpXmlPlan
{
    public int Index { get; init; }
    public int? Line { get; init; }
    public string Imo { get; set; } = "";
    public DateOnly? CreationDate { get; set; }
    public bool HasErrors { get; set; }
    public JsonObject Sections { get; } = new();
    public List<MeasurementEquipment> Equipment { get; } = [];
    public List<EmissionSource> Sources { get; } = [];
}

/// <summary>
/// "Upload data in bulk › Monitoring Plan" XML dosyasının TEKNİK doğrulaması (THETIS C16): zorunlu alanlar ve biçim.
/// İçerik değerlendirilmez. DTD / dış varlık çözümleme kapalıdır (XXE yok).
/// Biçim THETIS örneğiyle aynı: &lt;monitoringPlans&gt;&lt;monitoringPlan shipImoNumber="…"&gt;&lt;particulars/&gt;&lt;ship/&gt;…
/// Şema, örnekler ve kod listeleri: frontend/public/downloads/Bulk_Upload_Material.zip (tools/build_bulk_upload_material.py).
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
        ["BULK"] = "Bulk carrier", ["CHEMICAL"] = "Chemical tanker", ["COMBINATION"] = "Combination carrier",
        ["CONTAINER"] = "Container ship", ["CONTAINER_RORO"] = "Container/ro-ro cargo ship", ["GAS"] = "Gas carrier",
        ["GENERAL_CARGO"] = "General cargo ship", ["LNG"] = "LNG carrier", ["OIL"] = "Oil tanker", ["OTHER"] = "Other ship types",
        ["PASSENGER"] = "Passenger ship", ["REFRIGERATED"] = "Refrigerated cargo carrier", ["ROPAX"] = "Ro-pax ship",
        ["RORO"] = "Ro-ro ship", ["VEHICLE"] = "Vehicle carrier",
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
        ["MAIN_ENGINE"] = "Main engine", ["AUXILIARY_ENGINE"] = "Auxiliary engine", ["BOILER"] = "Boiler",
        ["GAS_TURBINE"] = "Gas turbine", ["INERT_GAS_GENERATOR"] = "Inert gas generator", ["OTHER"] = "Other",
    };
    public static readonly IReadOnlyDictionary<string, string> Methods = new Dictionary<string, string>
    {
        ["METHOD_A"] = "Method A: BDN and period stock takes of fuel tanks", ["METHOD_B"] = "Method B: Bunker fuel tank monitoring on-board",
        ["METHOD_C"] = "Method C: Flow meters for applicable combustion processes", ["METHOD_D"] = "Method D: Direct CO2 emissions measurement",
    };
    public static readonly IReadOnlyDictionary<string, string> UncertaintyTypes = new Dictionary<string, string>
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
        ["FUEL_SUPPLIER"] = "Fuel supplier", ["LABORATORY_TEST"] = "Laboratory test", ["MEASUREMENT_SYSTEMS"] = "Measurement systems",
    };
    public static readonly IReadOnlyDictionary<string, string> FuelDensity = new Dictionary<string, string>
    {
        ["FUEL_SUPPLIER"] = "Fuel supplier", ["LABORATORY_TEST"] = "Laboratory test", ["MEASUREMENT_SYSTEMS"] = "On-board measurement systems",
    };
    public static readonly IReadOnlyDictionary<string, string> FuelOrigins = new Dictionary<string, string>
    {
        ["FOSSIL"] = "Fossil fuel", ["FOSSIL_OIL"] = "Fossil oil fuel", ["NON_FOSSIL"] = "Non-fossil fuel",
    };
    public static readonly IReadOnlyDictionary<string, string> FactorReferences = new Dictionary<string, string>
    {
        ["DEFAULT"] = "Default (MEPC.245(66))", ["USER"] = "Defined by user",
    };

    // Prosedür satır öğeleri (plan bölümündeki dizi sırası)
    public static readonly string[] StdRows = ["title", "reference", "version", "description", "responsible", "location", "itSystem"];
    public static readonly string[] ActRows = ["title", "reference", "version", "description", "responsible", "formulaeAndDataSources", "location", "itSystem"];
    public static readonly string[] CargoRows = ["title", "reference", "version", "description", "unitOfCargo", "responsible", "formulaeAndDataSources", "location", "itSystem"];
    public static readonly string[] GapRows = ["title", "formulae", "description", "responsible", "dataSources", "location", "itSystem"];
    public static readonly string[] ExemptRows = ["minimumVoyages", "allVoyagesStartOrEndInMemberState", "exemptionConditionsFulfilled"];

    /// <summary>procedure code → (plan bölüm anahtarı, satır öğeleri, açıklama). MEAS_* "procedures" dizisinin 0/1. elemanıdır.</summary>
    public static readonly IReadOnlyDictionary<string, (string Key, string[] Rows, string Label)> Procedures = new Dictionary<string, (string, string[], string)>
    {
        ["MEAS_RECORDING"] = ("procedures#0", StdRows, "Measuring equipment: recording, retrieving, transmitting and storing information regarding measurements"),
        ["MEAS_QA"] = ("procedures#1", StdRows, "Measuring equipment: quality assurance of measuring equipment"),
        ["SRC_UPDATE"] = ("srcProc", StdRows, "Emission sources: update of CO2 emission sources"),
        ["FC_BUNKER"] = ("fcProcedure", StdRows, "Fuel consumption: determining fuel bunkered and fuel in tanks"),
        ["FC_CROSSCHECK"] = ("fcCross", StdRows, "Fuel consumption: cross-checks BDN / on-board measurement"),
        ["FC_DIFFERENTIATED"] = ("fcDiff", StdRows, "Fuel consumption: differentiated reporting criteria"),
        ["FC_DATA_GAPS"] = ("fcGaps", StdRows, "Fuel consumption: data gaps"),
        ["NAV_EXEMPTION"] = ("navExempt", ExemptRows, "Navigation: exemptions (Article 9(2))"),
        ["NAV_VOYAGES"] = ("navVoyages", ActRows, "Navigation: list of voyages"),
        ["NAV_DISTANCE"] = ("navDistance", ActRows, "Navigation: distance per voyage"),
        ["NAV_TIME"] = ("navTime", ActRows, "Navigation: time spent at sea"),
        ["NAV_GAP_DISTANCE"] = ("navGapDist", GapRows, "Navigation: data gaps regarding distance travelled"),
        ["NAV_GAP_TIME"] = ("navGapTime", GapRows, "Navigation: data gaps regarding time spent at sea"),
        ["CARGO"] = ("cargoAmount", CargoRows, "Cargo: amount of cargo carried & number of passengers"),
        ["CARGO_GAP"] = ("cargoGap", GapRows, "Cargo: data gaps regarding cargo carried"),
        ["QA_IT"] = ("qaProc", StdRows, "Control activities: quality assurance and reliability of IT"),
        ["INTERNAL_REVIEW"] = ("reviewProc", StdRows, "Control activities: internal reviews and validation of data"),
        ["CORRECTIONS"] = ("correctProc", StdRows, "Control activities: corrections and corrective actions"),
        ["OUTSOURCED"] = ("outsourceProc", StdRows, "Control activities: outsourced activities"),
        ["DOCUMENTATION"] = ("docProc", StdRows, "Control activities: documentation"),
        ["FURTHER_INFO"] = ("furtherProc", StdRows, "Further information"),
    };

    // ship öğesi → plan "ship" / "owner" bölüm alanı
    public static readonly (string El, string Section, string Key)[] ShipFields =
    [
        ("name", "ship", "name"), ("shipType", "ship", "type"), ("grossTonnage", "ship", "gt"), ("flag", "ship", "flag"),
        ("portOfRegistry", "ship", "registry"), ("homePort", "ship", "home"), ("iceClassPolarCode", "ship", "ice"),
        ("otherCharacteristics", "ship", "other"), ("deadweight", "ship", "dwt"), ("classificationSociety", "ship", "classSoc"),
        ("technicalEfficiency", "ship", "eff"),
        ("ownerNumber", "owner", "number"), ("ownerName", "owner", "name"), ("ownerTaxNumber", "owner", "tax"),
        ("ownerContactPerson", "owner", "contact"), ("ownerEmail", "owner", "email"), ("ownerTelephone", "owner", "phone"),
        ("ownerAddress", "owner", "address"), ("ownerCity", "owner", "city"), ("ownerCountry", "owner", "country"),
        ("ownerPrincipalPlace", "owner", "ppb"),
    ];
    public static readonly (string El, string Key)[] CompanyFields =
        [("nature", "nature"), ("number", "number"), ("name", "name"), ("principalPlace", "ppb"), ("address", "address"),
         ("city", "city"), ("country", "country"), ("countryOfRegistration", "registration")];
    public static readonly (string El, string Key)[] ContactFields =
        [("name", "name"), ("title", "title"), ("jobTitle", "jobTitle"), ("address", "address"), ("email", "email"), ("telephone", "phone")];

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
            log.Add(new("ERROR", null, e.LineNumber > 0 ? e.LineNumber : null, $"File: the file is not a valid XML document ({e.Message})"));
            return (plans, log);
        }
        var root = doc.Root!;
        if (root.Name.LocalName != "monitoringPlans")
        {
            log.Add(new("ERROR", null, LineOf(root), $"File: the root element must be monitoringPlans (found {root.Name.LocalName})"));
            return (plans, log);
        }
        var items = root.Elements().Where(e => e.Name.LocalName == "monitoringPlan").ToList();
        if (items.Count == 0) { log.Add(new("ERROR", null, LineOf(root), "File: no monitoringPlan was found")); return (plans, log); }
        if (items.Count > MaxPlans)
        {
            log.Add(new("ERROR", null, LineOf(root), $"File: the file contains {items.Count} monitoring plans; a file can hold up to {MaxPlans} monitoring plans"));
            return (plans, log);
        }
        for (var i = 0; i < items.Count; i++) plans.Add(ParsePlan(items[i], i + 1, log));
        return (plans, log);
    }

    private static int? LineOf(XObject x) => x is IXmlLineInfo li && li.HasLineInfo() ? li.LineNumber : null;
    private static XElement? Child(XElement? parent, string name) => parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);
    private static IEnumerable<XElement> Children(XElement? parent, string name) =>
        parent?.Elements().Where(e => e.Name.LocalName == name) ?? [];

    /// <summary>Alan kontrolleri; her hata "imo: section -> entity.field: message" biçiminde günlüğe yazılır.</summary>
    private sealed class Ctx(MpXmlPlan plan, List<MpXmlLogEntry> log)
    {
        private string Who => plan.Imo.Length > 0 ? plan.Imo : $"monitoringPlan[{plan.Index}]";
        public void Error(XObject? at, string where, string message)
        {
            plan.HasErrors = true;
            log.Add(new("ERROR", plan.Imo.Length > 0 ? plan.Imo : null, at is null ? plan.Line : LineOf(at), $"{Who}: {where}: {message}"));
        }
        public void Warn(XObject? at, string where, string message) =>
            log.Add(new("WARNING", plan.Imo.Length > 0 ? plan.Imo : null, at is null ? plan.Line : LineOf(at), $"{Who}: {where}: {message}"));

        public string Text(XElement? parent, string name, string where, bool required = false, int max = 2000)
        {
            var el = Child(parent, name);
            var value = el?.Value.Trim() ?? "";
            if (required && value.Length == 0) { Error(el ?? (XObject?)parent, $"{where}.{name}", "Please enter a value"); return ""; }
            if (value.Length > max) { Error(el, $"{where}.{name}", $"Maximum length is {max} characters"); return value[..max]; }
            return value;
        }

        public string Code(XElement? parent, string name, string where, IReadOnlyDictionary<string, string> codes, bool required = false)
        {
            var el = Child(parent, name);
            var raw = el?.Value.Trim() ?? "";
            if (raw.Length == 0) { if (required) Error(el ?? (XObject?)parent, $"{where}.{name}", "Please enter a value"); return ""; }
            if (codes.TryGetValue(raw.ToUpperInvariant(), out var label)) return label;
            Error(el, $"{where}.{name}", $"Invalid code '{raw}'");
            return "";
        }

        public List<(string Code, string Label)> Codes(XElement? parent, string name, string where, IReadOnlyDictionary<string, string> codes, bool required = false)
        {
            var list = new List<(string, string)>();
            var invalid = 0;
            foreach (var el in Children(parent, name))
            {
                var raw = el.Value.Trim().ToUpperInvariant();
                if (raw.Length == 0) continue;
                if (codes.TryGetValue(raw, out var label)) { if (!list.Any(x => x.Item1 == raw)) list.Add((raw, label)); }
                else { invalid++; Error(el, $"{where}.{name}", $"Invalid code '{el.Value.Trim()}'"); }
            }
            if (required && list.Count == 0 && invalid == 0) Error(parent, $"{where}.{name}", "Please enter a value");
            return list;
        }

        public decimal? Number(XElement? parent, string name, string where, decimal min, decimal max, bool required = false)
        {
            var el = Child(parent, name);
            var raw = el?.Value.Trim() ?? "";
            if (raw.Length == 0) { if (required) Error(el ?? (XObject?)parent, $"{where}.{name}", "Please enter a value"); return null; }
            if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
            { Error(el, $"{where}.{name}", "Please enter a valid number"); return null; }
            if (n < min || n > max)
            { Error(el, $"{where}.{name}", $"Value must be between {min.ToString(CultureInfo.InvariantCulture)} and {max.ToString(CultureInfo.InvariantCulture)}"); return null; }
            return n;
        }
    }

    private static MpXmlPlan ParsePlan(XElement x, int index, List<MpXmlLogEntry> log)
    {
        var plan = new MpXmlPlan { Index = index, Line = LineOf(x) };
        var c = new Ctx(plan, log);

        var imo = (x.Attribute("shipImoNumber")?.Value ?? "").Trim();
        if (imo.Length == 0) c.Error(x, "monitoringPlan.shipImoNumber", "Please enter a value");
        else if (!System.Text.RegularExpressions.Regex.IsMatch(imo, "^[0-9]{7}$"))
            c.Error(x, "monitoringPlan.shipImoNumber", $"Invalid IMO number '{imo}'");
        else plan.Imo = imo;

        // --- particulars ---
        var particulars = Child(x, "particulars");
        var created = c.Text(particulars, "creationDate", "particulars -> monitoringPlanParticulars", max: 10);
        if (created.Length > 0)
        {
            if (DateOnly.TryParseExact(created, "dd-MM-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                && d <= DateOnly.FromDateTime(DateTime.UtcNow)) plan.CreationDate = d;
            else c.Error(Child(particulars, "creationDate"), "particulars -> monitoringPlanParticulars.creationDate", "Please enter a valid past date (dd-MM-yyyy)");
        }

        // --- ship (+ owner alanları) ---
        var ship = Child(x, "ship");
        const string sw = "ship -> monitoringPlanShip";
        var s = new JsonObject { ["imo"] = imo };
        var owner = new JsonObject();
        foreach (var (el, section, key) in ShipFields)
        {
            string value = el switch
            {
                "name" => c.Text(ship, el, sw, required: true, max: 200),
                "shipType" => c.Code(ship, el, sw, ShipTypes, required: true),
                "flag" => c.Code(ship, el, sw, Countries, required: true),
                "ownerCountry" => c.Code(ship, el, sw, Countries),
                "grossTonnage" or "deadweight" => c.Number(ship, el, sw, 0, 10_000_000)?.ToString(CultureInfo.InvariantCulture) ?? "",
                _ => c.Text(ship, el, sw, max: 500),
            };
            (section == "ship" ? s : owner)[key] = value;
        }
        plan.Sections["ship"] = s;
        plan.Sections["owner"] = owner;
        plan.Sections["company"] = Fields(c, Child(x, "company"), "company -> monitoringPlanCompany", CompanyFields, ["country", "countryOfRegistration"]);
        plan.Sections["contact"] = Fields(c, Child(x, "contactPerson"), "contactPerson -> monitoringPlanContactPerson", ContactFields, []);

        // --- measuringEquipment ---
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        foreach (var (eq, i) in Children(Child(x, "measuringEquipment"), "measuringEquipmentEntry").Select((e, i) => (e, i)))
        {
            var w = $"measuringEquipment[{i + 1}] -> measuringEquipmentEntry";
            var name = c.Text(eq, "name", w, required: true, max: 200);
            if (name.Length > 0 && !names.Add(name)) c.Error(Child(eq, "name"), $"{w}.name", $"Measuring equipment '{name}' is defined more than once");
            var applied = c.Codes(eq, "appliedToCode", w, AppliedTo, required: true);
            var other = c.Text(eq, "otherAppliedTo", w, max: 150);
            if (applied.Any(a => a.Code == "OTHER") && other.Length == 0) c.Error(eq, $"{w}.otherAppliedTo", "Please enter a value");
            var appliedText = string.Join(", ", applied.Select(a => a.Code == "OTHER" ? $"Other ({other})" : a.Label));
            if (appliedText.Length > 200) c.Error(eq, $"{w}.appliedToCode", "Maximum length is 200 characters");
            plan.Equipment.Add(new MeasurementEquipment
            {
                Name = name, AppliedTo = Clip(appliedText, 200),
                TechnicalDescription = c.Text(eq, "technicalDescription", w), CreatedAt = now.AddMilliseconds(i),
            });
        }

        // --- emissionSources ---
        foreach (var (src, i) in Children(Child(x, "emissionSources"), "emissionSourceEntry").Select((e, i) => (e, i)))
        {
            var w = $"emissionSources[{i + 1}] -> emissionSourceEntry";
            var type = c.Code(src, "emissionSourceTypeCode", w, SourceTypes, required: true);
            var name = c.Text(src, "name", w, required: true, max: 200);
            var idNo = c.Text(src, "identificationNumber", w, max: 100);
            var fuels = c.Codes(src, "fuelTypeCode", w, Fuels, required: true);
            var methods = c.Codes(src, "monitoringMethodCode", w, Methods, required: true);
            var equipment = EquipmentRefs(c, src, w, names);
            var methodText = string.Join(", ", methods.Select(m => m.Label));
            if (methodText.Length > 200) c.Error(src, $"{w}.monitoringMethodCode", "Maximum length is 200 characters");
            var ident = name.Length > 0 ? $"{name}{(idNo.Length > 0 ? $" ({idNo})" : "")}" : idNo;
            plan.Sources.Add(new EmissionSource
            {
                Number = (i + 1).ToString(CultureInfo.InvariantCulture), SourceType = type, Name = name, IdentificationNumber = idNo,
                Identification = Clip(ident, 200),
                RatingPower = c.Number(src, "ratedPower", w, 0, 1_000_000),
                Sfoc = c.Number(src, "sfoc", w, 0, 10_000),
                InstallYear = (int?)c.Number(src, "yearOfInstallation", w, 1900, 2100),
                FuelTypes = string.Join(", ", fuels.Select(f => f.Label)),
                MonitoringMethod = Clip(methodText, 200),
                EquipmentDescription = Clip(string.Join("; ", equipment), 1000),
                UncertaintyBasis = c.Code(src, "uncertaintyTypeCode", w, UncertaintyTypes, required: true),
                Uncertainty = c.Number(src, "uncertainty", w, 0, 100, required: true)?.ToString(CultureInfo.InvariantCulture) ?? "",
                TechnicalDescription = c.Text(src, "otherTechnicalDescription", w),
                CreatedAt = now.AddMilliseconds(i),
            });
        }

        // --- fuelTanks ---
        var tanks = new JsonArray();
        foreach (var (tk, i) in Children(Child(x, "fuelTanks"), "fuelTankEntry").Select((e, i) => (e, i)))
        {
            var w = $"fuelTanks[{i + 1}] -> fuelTankEntry";
            tanks.Add(new JsonObject
            {
                ["number"] = (i + 1).ToString(CultureInfo.InvariantCulture),
                ["identification"] = c.Text(tk, "identification", w, required: true, max: 200),
                ["technicalDescription"] = c.Text(tk, "otherTechnicalDescription", w),
                ["fuelTypes"] = string.Join(", ", c.Codes(tk, "fuelTypeCode", w, Fuels, required: true).Select(f => f.Label)),
                ["monitoringMethod"] = string.Join(", ", c.Codes(tk, "monitoringMethodCode", w, Methods).Select(m => m.Label)),
                ["equipment"] = string.Join("; ", EquipmentRefs(c, tk, w, names)),
                ["uncertaintyBasis"] = c.Code(tk, "uncertaintyTypeCode", w, UncertaintyTypes, required: true),
                ["uncertainty"] = c.Number(tk, "uncertainty", w, 0, 100, required: true)?.ToString(CultureInfo.InvariantCulture) ?? "",
                ["density"] = string.Join(", ", c.Codes(tk, "densityMethodCode", w, TankDensity).Select(d => d.Label)),
            });
        }
        if (tanks.Count > 0) plan.Sections["tanks"] = tanks;

        // --- fuelTypes (fuel types and emission factors) ---
        var fuelTypes = new JsonArray();
        var seen = new HashSet<string>();
        foreach (var (ft, i) in Children(Child(x, "fuelTypes"), "fuelTypeEntry").Select((e, i) => (e, i)))
        {
            var w = $"fuelTypes[{i + 1}] -> fuelTypeEntry";
            var origin = c.Code(ft, "fuelOriginCode", w, FuelOrigins, required: true);
            var code = (Child(ft, "fuelTypeCode")?.Value.Trim() ?? "").ToUpperInvariant();
            var type = c.Code(ft, "fuelTypeCode", w, Fuels, required: true);
            var other = c.Text(ft, "otherFuelType", w, max: 200);
            if (code == "OTHER" && other.Length == 0) c.Error(ft, $"{w}.otherFuelType", "Please enter a value");
            var reference = c.Code(ft, "referenceCode", w, FactorReferences, required: true);
            var userDefined = (Child(ft, "referenceCode")?.Value.Trim() ?? "").Equals("USER", StringComparison.OrdinalIgnoreCase);
            var factor = c.Number(ft, "emissionFactor", w, 0, 10, required: userDefined);
            if (!userDefined && reference.Length > 0)
            {
                if (DefaultFactors.TryGetValue(code, out var def)) factor = def;
                else if (type.Length > 0) c.Error(ft, $"{w}.referenceCode", $"No default emission factor for fuel type {code}; use USER and enter emissionFactor");
            }
            var methodology = c.Text(ft, "methodology", w);
            if (userDefined && methodology.Length == 0) c.Error(ft, $"{w}.methodology", "Please enter a value");
            if (type.Length > 0 && !seen.Add($"{origin}|{(code == "OTHER" ? other : type)}"))
                c.Error(ft, $"{w}.fuelTypeCode", "This fuel type is already in the table");
            fuelTypes.Add(new JsonObject
            {
                ["origin"] = origin, ["type"] = type, ["other"] = other, ["reference"] = reference,
                ["factor"] = factor?.ToString(CultureInfo.InvariantCulture) ?? "", ["methodology"] = methodology,
                ["density"] = string.Join(", ", c.Codes(ft, "densityMethodCode", w, FuelDensity).Select(d => d.Label)),
            });
        }
        if (fuelTypes.Count > 0) plan.Sections["fuelTypes"] = fuelTypes;

        // --- procedures ---
        var meas = new JsonArray { Empty(StdRows.Length), Empty(StdRows.Length) };
        var measSet = false;
        var codes = new HashSet<string>();
        foreach (var pr in Children(Child(x, "procedures"), "procedureEntry"))
        {
            var raw = (pr.Attribute("code")?.Value ?? "").Trim();
            var code = raw.ToUpperInvariant();
            var w = $"procedures[{(raw.Length > 0 ? raw : "?")}] -> procedureEntry";
            if (!Procedures.TryGetValue(code, out var def)) { c.Error(pr, $"{w}.code", $"Invalid code '{raw}'"); continue; }
            if (!codes.Add(code)) { c.Error(pr, $"{w}.code", "Procedure is defined more than once"); continue; }
            var values = new JsonArray(def.Rows.Select(r => (JsonNode?)JsonValue.Create(c.Text(pr, r, w))).ToArray());
            foreach (var unknown in pr.Elements().Where(e => !def.Rows.Contains(e.Name.LocalName)))
                c.Warn(unknown, $"{w}.{unknown.Name.LocalName}", "Unknown element was ignored");
            if (def.Key.StartsWith("procedures#", StringComparison.Ordinal)) { meas[int.Parse(def.Key[^1..], CultureInfo.InvariantCulture)] = values; measSet = true; }
            else plan.Sections[def.Key] = values;
        }
        if (measSet) plan.Sections["procedures"] = meas;

        string[] known = ["particulars", "ship", "company", "contactPerson", "measuringEquipment", "emissionSources", "fuelTanks", "fuelTypes", "procedures"];
        foreach (var unknown in x.Elements().Where(e => !known.Contains(e.Name.LocalName)))
            c.Warn(unknown, unknown.Name.LocalName, "Unknown element was ignored");
        return plan;
    }

    private static JsonArray Empty(int n) => new(Enumerable.Range(0, n).Select(_ => (JsonNode?)JsonValue.Create("")).ToArray());
    private static string Clip(string v, int max) => v.Length > max ? v[..max] : v;

    private static List<string> EquipmentRefs(Ctx c, XElement parent, string where, HashSet<string> names)
    {
        var list = new List<string>();
        foreach (var el in Children(parent, "measuringEquipmentName"))
        {
            var name = el.Value.Trim();
            if (name.Length == 0) continue;
            if (!names.Contains(name)) c.Error(el, $"{where}.measuringEquipmentName", $"Measuring equipment '{name}' is not defined in measuringEquipment");
            else if (!list.Contains(name, StringComparer.OrdinalIgnoreCase)) list.Add(name);
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    private static JsonObject Fields(Ctx c, XElement? section, string where, (string El, string Key)[] fields, string[] countryEls)
    {
        var o = new JsonObject();
        foreach (var (el, key) in fields)
            o[key] = countryEls.Contains(el) ? c.Code(section, el, where, Countries) : c.Text(section, el, where, max: 500);
        return o;
    }
}
