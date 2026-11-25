// @ts-nocheck
/* index.html THETIS-MRV prototipinden BİREBİR taşındı. Görsel/davranış 1:1. */
import { api } from '../api'

export function boot() {
/* ===================== Data ===================== */
const FLAGS = {
  Turkiye: '<svg class="flag" viewBox="0 0 30 20"><rect width="30" height="20" fill="#e30a17"/><circle cx="11" cy="10" r="5" fill="#fff"/><circle cx="12.3" cy="10" r="4" fill="#e30a17"/><polygon fill="#fff" points="17,10 20.5,8.8 18.3,11.8 18.3,8.2 20.5,11.2"/></svg>',
  Malta: '<svg class="flag" viewBox="0 0 30 20"><rect width="15" height="20" fill="#fff"/><rect x="15" width="15" height="20" fill="#cf142b"/></svg>',
  Italy: '<svg class="flag" viewBox="0 0 30 20"><rect width="10" height="20" fill="#009246"/><rect x="10" width="10" height="20" fill="#fff"/><rect x="20" width="10" height="20" fill="#ce2b37"/></svg>',
  Spain: '<svg class="flag" viewBox="0 0 30 20"><rect width="30" height="20" fill="#aa151b"/><rect y="5" width="30" height="10" fill="#f1bf00"/></svg>',
  Germany: '<svg class="flag" viewBox="0 0 30 20"><rect width="30" height="7" fill="#000"/><rect y="7" width="30" height="6" fill="#dd0000"/><rect y="13" width="30" height="7" fill="#ffce00"/></svg>',
};
const flag = c => c ? (FLAGS[c] || '') + esc(c) : '';

// Placeholder contact details — replace with real values.
const COMPANIES = {
  4068111: {
    id: 7104, imo: '4068111', name: 'Arkas Denizcilik ve Nakliyat A.S.', country: 'Turkiye',
    address: 'Arkas Binasi, Burgaz Caddesi 3, Orta Mah, Tuzla, 34956 Istanbul, Turkey',
    city: 'Istanbul', ppb: 'Tuzla, Istanbul, Turkey', ms: 'Italy',
    contact: { name: 'Contact Person', title: 'Chief Engineer', jobTitle: 'Company Environmental Management Superintendent',
               address: 'Arkas Binasi, Burgaz Caddesi 3, Orta Mah, Tuzla, 34956 Istanbul, Turkey',
               email: 'contact@example.com', phone: '+90 000 000 00 00' },
    authority: { ms: 'Italy', date: '01-02-2024', year: '2024', criteria: '3gf.1.b',
                 contacts: [{ name: 'Authority Contact', email: '', phone: '', website: '', address: '' }] },
  },
  4157668: {
    id: 7105, imo: '4157668', name: 'Arkas Konteyner Tasimacilik A.S.', country: 'Turkiye',
    address: 'Arkas Binasi, Burgaz Caddesi 3, Orta Mah, Tuzla, 34956 Istanbul, Turkey',
    city: 'Istanbul', ppb: 'Tuzla, Istanbul, Turkey', ms: 'Spain',
    contact: { name: 'Contact Person', title: '', jobTitle: '', address: '', email: 'contact@example.com', phone: '' },
    authority: { ms: 'Spain', date: '01-02-2024', year: '2024', criteria: '3gf.1.b',
                 contacts: [{ name: 'Authority Contact', email: '', phone: '', website: '', address: '' }] },
  },
  '0415638': {
    id: 7106, imo: '0415638', name: 'SCORPIUS SHIPPING LTD', country: 'Malta',
    address: '', city: '', ppb: '', ms: '', contact: { name: '', title: '', jobTitle: '', address: '', email: '', phone: '' },
    authority: { ms: '', date: '', year: '', criteria: '', contacts: [] },
  },
  1852904: {
    id: 7107, imo: '1852904', name: 'Limar Liman ve Gemi Isletmeleri A.S.', country: 'Turkiye',
    address: '', city: '', ppb: '', ms: '', contact: { name: '', title: '', jobTitle: '', address: '', email: '', phone: '' },
    authority: { ms: '', date: '', year: '', criteria: '', contacts: [] },
  },
};

const VERIFIERS = {
  DNV: { number: '', name: 'DNV', address: 'Brooktorkai 18', city: '20457 Hamburg', ppb: 'Germany', country: 'Germany',
         registeredBy: 'Verifier User (verifier@example.com)', nab: 'German national accreditation body (DAkkS)',
         accreditation: 'VS-16026-01', contact: { name: '', email: '' } },
};

// One row per company + reporting period (CER = Company Emission Report).
const ROWS = [
  { imo: '4068111', ships: 1,  shipsErs: 1,  cer: 'Draft', cvr: '', period: 2026, co2: 0,      verifier: 'DNV', ms: 'Italy' },
  { imo: '4157668', ships: 1,  shipsErs: 1,  cer: 'Draft', cvr: '', period: 2026, co2: 1320,   verifier: 'DNV', ms: 'Spain' },
  { imo: '4068111', ships: 37, shipsErs: 37, cer: 'Submitted to Administering Authority', cvr: 'Satisfactory', period: 2025, co2: 122100, verifier: 'DNV', ms: 'Italy' },
  { imo: '4157668', ships: 11, shipsErs: 11, cer: 'Submitted to Administering Authority', cvr: 'Satisfactory', period: 2025, co2: 10447,  verifier: 'DNV', ms: 'Spain' },
  { imo: '4068111', ships: 34, shipsErs: 34, cer: 'Submitted to Administering Authority', cvr: 'Satisfactory', period: 2024, co2: 106131, verifier: 'DNV', ms: 'Italy' },
  { imo: '4157668', ships: 10, shipsErs: 10, cer: 'Submitted to Administering Authority', cvr: 'Satisfactory', period: 2024, co2: 7767,   verifier: 'DNV', ms: 'Spain' },
  { imo: '0415638', ships: 0,  shipsErs: null, cer: '', cvr: '', period: null, co2: null, verifier: '', ms: '' },
  { imo: '1852904', ships: 0,  shipsErs: null, cer: '', cvr: '', period: null, co2: null, verifier: '', ms: '' },
  { imo: '4068111', ships: 40, shipsErs: null, cer: '', cvr: '', period: null, co2: null, verifier: 'DNV', ms: '' },
  { imo: '4157668', ships: 10, shipsErs: null, cer: '', cvr: '', period: null, co2: null, verifier: 'DNV', ms: '' },
].map((r, i) => ({ ...r, key: i, alert: '', company: COMPANIES[r.imo].name, country: COMPANIES[r.imo].country }));

// MY FLEET rows as in the reference photos (first page of the "Arkas Denizcilik" + "Verified as Satisfactory" results).
// mpStatus / erStatus follow the report state model in the project document (Tablo 2.5); docDate = DoC issue date.
const fleetShip = (imo, name, flag, type, period, extra = {}) => ({
  imo, name, flag, type, period, periodNote: '', company: '4068111', verifier: 'DNV', inFleet: true, gt: null,
  mp: '', er: 'Verified as Satisfactory', report: 'MRV: Submitted to Administering Authority', vr: 'MRV: Satisfactory',
  feuRp: '', feuVr: '', feuMp: '', doc: '', scope: '',
  mpStatus: 'Approved', erStatus: 'Verified', docDate: '', ...extra,
});
const SHIPS = [
  fleetShip('9308182', 'TURKON EGYPT', 'Turkiye', 'Container ship', 2026, { id: 16594, mpId: 73893, gt: 32968, periodNote: 'from 01/01 to 16/03', erStatus: 'Submitted to Authority', docDate: '12-04-2026' }),
  fleetShip('9126742', 'ROZA A', 'Turkiye', 'Container ship', 2025, { erStatus: 'Verified', docDate: '20-03-2026' }),
  fleetShip('9126754', 'TOMRIZ A', 'Turkiye', 'Container ship', 2025, { erStatus: 'Submitted to Verifier' }),
  fleetShip('9127459', 'ALLEGRI', 'Malta', 'Container ship', 2025, { erStatus: 'Accepted', docDate: '15-03-2026' }),
  fleetShip('9226504', 'TEOMAN A', 'Malta', 'Container ship', 2025, { erStatus: 'Submitted to Authority', docDate: '28-03-2026' }),
  fleetShip('9226516', 'CINZIA A', 'Malta', 'Container ship', 2025, { mpStatus: 'Submitted to Verifier', erStatus: 'Draft' }),
  fleetShip('9232151', 'ZEYNEP C', 'Turkiye', 'Bulk carrier', 2025, { erStatus: 'Submitted to Verifier' }),
  fleetShip('9238064', 'DANIEL A', 'Turkiye', 'Container ship', 2025, { erStatus: 'Correction requested' }),
  fleetShip('9238076', 'ONUR G.A', 'Malta', 'Container ship', 2025, { erStatus: 'Verified', docDate: '22-03-2026' }),
  fleetShip('9242285', 'AURETTE A', 'Malta', 'Container ship', 2025, { mpStatus: 'Submitted to Authority', erStatus: 'In quality control' }),
].map((s, i) => ({ id: 16600 + i, mpId: 73900 + i, ...s, key: i, alert: '', companyName: COMPANIES[s.company].name }));

/* ---------- Monitoring plans ---------- */
const FUELS = 'BIO DIESEL (BIO_DIESEL)\nDiesel oil (MDO)\nGas oil (MGO)\nHVO (HVO)\nHeavy fuel oil (HFO)\nLight fuel oil (LFO)';
const METHOD_A = 'Method A: BDN and periodic stocktakes of fuel tanks';
const METHOD_B = 'Method B: Bunker fuel tank monitoring on-board';
const PROCEDURE_TITLES = ['Procedures for recording, retrieving, transmitting and storing information regarding measurements',
  'Procedures for ensuring quality assurance of measuring equipment'];
const PROCEDURE_ROWS = ['Title of procedure', 'Reference to existing procedure', 'Version of existing procedure',
  'Description of procedures (A brief description of the procedure can be provided if already existing outside the monitoring plan)',
  'Name of person or position responsible for this procedure', 'Location where records are kept', 'Name of IT system used (where applicable)'];
const emptyProc = () => PROCEDURE_ROWS.map(() => '');
// Single-procedure value arrays (PROCEDURE_ROWS order) used by the fuel-types / fuel-consumption / CCS tabs.

// Monitoring plan of 9308182 as in the reference photos. Values ending in … are cut off in the photos;
// owner and contact details are placeholders.
const MONITORING_PLANS = {
  73893: {
    status: 'Approved',
    particulars: { created: '17-04-2026', firstToVerifier: '19-03-2024', firstApprovalAA: '11-05-2025', status: 'Approved', firstToAA: '22-03-2024' },
    ship: { imo: '9308182', name: 'PIERRE A', flag: 'Malta', type: 'Container ship', gt: '32968', registry: 'Valletta', psc: 'Container',
            dwt: '39851 m tonnes', home: 'Valletta', ice: 'No Ice Class', classSoc: 'American Bureau of Shipping', eff: 'EEXI (16.56 gCO₂/t·nm)', other: '' },
    owner: { number: '0415638', name: 'Scorpius Shipping Limited', tax: '', contact: 'Company Environmental Management Superintendent',
             email: 'owner@example.com', phone: '+000 0000 0000', address: 'CENTRIS BUSINESS GATEWAY II, LEVEL 4, TRIQ IS-SA…',
             city: 'Birkirkara', country: 'Malta', ppb: '' },
    company: { nature: 'ISM Company', number: '4068111', name: 'Arkas Denizcilik ve Nakliyat A.S.', ppb: 'Tuzla, Istanbul, Turkey',
               address: 'Arkas Binasi, Burgaz Caddesi 3, Orta Mah, Tuzla, 34956 Istanbul, Turkey', city: 'Istanbul', country: 'Turkiye', registration: '' },
    contact: { name: 'Contact Person', title: 'Chief Engineer', jobTitle: 'Company Environmental Management Superintendent',
               address: 'Arkas Binasi, Burgaz Caddesi 3, Orta Mah, Tuzla, 34956 Istanbul, Turkey', email: 'contact@example.com', phone: '+90 000 000 00 00' },
    equipment: [
      { name: 'Manual Sounding Meter and Table', appliedTo: 'Tanks', description: 'Manual Sounding Meters are renewed once they are deformed or broken. There ar…' },
      { name: 'Thermometer', appliedTo: 'Tanks', description: 'PT100 and regular type thermometers are used onboard. Calibration of these ther…' },
    ],
    // One array of values per PROCEDURE_TITLES entry, in PROCEDURE_ROWS order.
    procedures: [
      ['Recording, retrieving, transmitting and storing information regarding measurements', '', '',
       'Fuel consumption data is recorded manually on board. The vessel is reporting the data in electronic form daily to the office in standardized formats; ' +
       'the data is then stored, processed, and analyzed ashore. Relevant data is stored for at least 5 years.\n' +
       'The Chief Engineer responsible for recording fuel measurements performing manual daily tank soundings. Both Master and Chief Engineer are ' +
       'responsible for retrieving these values and entering them into s-Insight Log Recorder in order to send them to Cloud.',
       'Master and Chief Engineer', 'On board and ashore', 's-Insight Log Recorder'],
      ['Ensuring quality assurance of measuring equipment', '', '', '', '', '', ''],
    ],
    sources: [
      { no: 1, ident: 'Main engine\n(Doosan Engine Co. 8K80MC-…', cls: 'ICE (other)', fuels: FUELS, method: METHOD_A, equip: '', unc: '7.5',
        other: 'Year of Installation: …\nRating Power: 28…\nSFOC: 171 g / kWh' },
      ...[2, 3, 4].map(no => ({ no, ident: 'Auxiliary engine\n(STX Engine Co. Ltd. MAN 8L…', cls: 'ICE (other)', fuels: FUELS, method: METHOD_A, equip: '',
        unc: '7.5', other: 'Year of Installation: …\nRating Power: 16…\nSFOC: 198 g / kWh' })),
    ],
    tanks: [
      ...[[1, 'All HFO'], [2, 'ALL HFO'], [3, 'ALL MDO / MGO']].map(([no, ident]) =>
        ({ no, ident, fuels: FUELS, method: `${METHOD_A}\n${METHOD_B}`, equip: '', unc: '7.5', density: 'Fuel supplier' })),
      { no: 4, ident: 'Storage Tank(s)', fuels: FUELS, method: `${METHOD_A}\n${METHOD_B}`, equip: 'Manual Sounding Meter and Table\nThermometer',
        unc: '7.5', density: 'Fuel supplier' },
    ],
    fuelTypes: [
      { origin: 'Fossil fuel', type: 'Heavy fuel oil (HFO)', ef: '', density: '', desc: 'Fuel supplier' },
      { origin: 'Fossil fuel', type: 'Light fuel oil (LFO)', ef: '', density: '', desc: 'Fuel supplier' },
      { origin: 'Fossil fuel', type: 'Diesel oil (MDO)', ef: '', density: '', desc: 'Fuel supplier' },
      { origin: 'Biofuel', type: 'HVO (HVO)', ef: '', density: '', desc: 'Fuel supplier' },
      { origin: 'Biofuel', type: 'BIO DIESEL (BIO_DIESEL)', ef: '', density: '', desc: 'Fuel supplier' },
      { origin: 'Fossil fuel', type: 'Gas oil (MGO)', ef: '', density: '', desc: 'Fuel supplier' },
    ],
    efProcedure: ['Determination of emission factors', '', '',
      'Emission factors are determined as per Annex I Part A of the MRV regulation. The default values, as contained in the table of the Annex, ' +
      'are applied for the emission sources used on board the ship unless actual values are used as indicated in the fuel types table of the Monitoring Plan. ' +
      'If applied, actual emission factor and slippage factor values are certified by means of laboratory testing or direct emissions measurements. ' +
      'Whenever a new fuel is used, a new emission source is installed or an existing emission source is replaced, the Monitoring Plan will be revised ' +
      'accordingly. The Verifier will be informed without undue delay.',
      'Technical Manager & Company Environmental Management Superintendent', 'On board and ashore', 's-Insight Log Recorder'],
    fcProcedure: ['Determination of fuel bunkered and fuel in tanks', '', '',
      'The amount of fuel bunkered and the amount of fuel remaining in tanks are determined on the basis of measurements. For bunkered fuel, the mass is ' +
      'derived from the Bunker Delivery Note (BDN) and cross-checked with on-board measurements (tank soundings). The density is taken from the BDN or ' +
      'determined by the fuel supplier. The fuel remaining in tanks at the start and end of each reporting period, and at the start and end of each voyage, ' +
      'is calculated from manual tank soundings together with the measured density and temperature. Each measurement is recorded in the s-Insight Log Recorder. ' +
      'The Chief Engineer performs daily soundings and cross-checks the bunkered quantity against the BDN at each bunkering operation.',
      'Master and Chief Engineer', 'On board and ashore', 's-Insight Log Recorder'],
    fcDiff: ['Determination of fuel consumption per differentiated reporting criterion', '', '',
      'Fuel consumption is allocated to each required differentiated reporting criterion (e.g. laden / ballast condition, ice conditions and, where ' +
      'applicable, per voyage category) on the basis of the daily noon reports and the voyage log. Time at sea, time at berth and the operational condition ' +
      'are recorded for every voyage leg and used to split the total consumption into the reported categories.',
      'Master and Chief Engineer', 'On board and ashore', 's-Insight Log Recorder'],
    fcGaps: ['Estimation of fuel consumption in case of data gaps', '', '',
      'Where a measured value is missing or invalid, the value is first corrected using secondary data (BDN / remaining-on-board difference, engine records). ' +
      'If no secondary data is available, a back-up method defined in the Monitoring Plan is used. Only as a last resort is the value estimated conservatively, ' +
      'so that the fuel consumption and the resulting emissions are not under-stated. Every data gap and the method used to fill it are documented and reported ' +
      'to the Verifier.',
      'Master and Chief Engineer', 'On board and ashore', 's-Insight Log Recorder'],
    ccs: [],
  },
};
// Ships without a plan in the photos get an empty one built from their fleet row.
function monitoringPlan(s) {
  // Gerçek gemide s.company boş olabilir → COMPANIES[''] undefined; güvenli varsayılan (sayfa çökmesin)
  const c = COMPANIES[s.company] || { imo: '', name: s.companyName || '', ppb: '', address: '', city: '', country: '', contact: { name: '', email: '' } };
  return MONITORING_PLANS[s.mpId] ||= {
    status: '',
    particulars: { created: '', firstToVerifier: '', firstApprovalAA: '', status: '', firstToAA: '' },
    ship: { imo: s.imo, name: s.name, flag: s.flag, type: s.type, gt: s.gt ?? '', registry: '', psc: '', dwt: '', home: '', ice: '', classSoc: '', eff: '', other: '' },
    owner: { number: '', name: '', tax: '', contact: '', email: '', phone: '', address: '', city: '', country: '', ppb: '' },
    company: { nature: 'ISM Company', number: c.imo, name: c.name, ppb: c.ppb, address: c.address, city: c.city, country: c.country, registration: '' },
    contact: { ...c.contact },
    equipment: [], procedures: PROCEDURE_TITLES.map(emptyProc), sources: [], tanks: [],
    fuelTypes: [], efProcedure: emptyProc(), fcProcedure: emptyProc(), fcDiff: emptyProc(), fcGaps: emptyProc(), ccs: [],
  };
}

// Filter option lists that are not visible in the reference photos are best guesses.
const SHIP_TYPES = ['Bulk carrier', 'Chemical tanker', 'Combination carrier', 'Container ship', 'Container/ro-ro cargo ship', 'Gas carrier', 'General cargo ship',
                    'LNG carrier', 'Oil tanker', 'Other ship types', 'Passenger ship', 'Refrigerated cargo carrier', 'Ro-pax ship', 'Ro-ro ship', 'Vehicle carrier'];
const ER_STATUSES = ['Draft', 'Submitted to Verifier', 'Verified as Satisfactory', 'Verified as Not Satisfactory', 'Submitted to Administering Authority'];
const MP_STATUSES = ['Draft', 'Submitted', 'Assessed'];
const VR_STATUSES = ['Satisfactory', 'Not satisfactory'];
const FEU_STATUSES = ['Draft', 'Submitted to Verifier', 'Verified as Satisfactory', 'Submitted to Administering Authority'];
const DOC_STATUSES = ['Issued', 'Not issued'];
const SCOPES = ['EU MRV', 'EU ETS', 'FuelEU'];
const PERIODS = ['2026', '2025', '2024', '2023', '2022', '2021', '2020', '2019', '2018'];

// Public GHG Emission Report — sample of the public data shown on the real site.
const REPORT = [
  { imo: '1007213', name: 'OCTOPUS', type: 'Other ship types', company: "CAMPER & NICHOLSONS INT'L-SWZ", period: 2025, co2: 0, co2eq: 0 },
  { imo: '1007213', name: 'OCTOPUS', type: 'Other ship types', company: '', period: 2023, co2: 4900.59, co2eq: 0 },
  { imo: '1013169', name: 'MSC SERENA', type: 'Container ship', company: 'MSC SHIPMANAGEMENT LIMITED', period: 2025, co2: 4524.90112, co2eq: 4785.45788 },
  { imo: '1013664', name: 'AFRICAN PEACOCK', type: 'Bulk carrier', company: 'CSL MARITIME S.A.-TOKYO BRANCH', period: 2024, co2: 0, co2eq: 0 },
  { imo: '1013676', name: 'AQUADONNA', type: 'Bulk carrier', company: 'BLUEOCEAN SHIPMANAGEMENT INC.', period: 2025, co2: 5539.37921, co2eq: 5626.00249 },
  { imo: '1013676', name: 'AQUADONNA', type: 'Bulk carrier', company: 'BLUEOCEAN SHIPMANAGEMENT INC.', period: 2024, co2: 2322.8344, co2eq: 2358.93908 },
  { imo: '1013937', name: 'JEFFREYS BAY', type: 'Chemical tanker', company: 'SYNERGY PACIFIC PRIVATE LIMITED', period: 2025, co2: 1614.197, co2eq: 1639.61727 },
  { imo: '1013949', name: 'NORD MATE', type: 'Chemical tanker', company: 'SYNERGY PACIFIC PRIVATE LIMITED', period: 2025, co2: 3701.78778, co2eq: 3759.66873 },
  { imo: '1013951', name: 'UM EDO', type: 'Chemical tanker', company: 'SYNERGY PACIFIC PRIVATE LIMITED', period: 2025, co2: 317.7086, co2eq: 322.69239 },
  { imo: '1013963', name: 'STENA CONQUEST', type: 'Chemical tanker', company: 'SYNERGY PACIFIC PRIVATE LIMITED', period: 2025, co2: 4988.84084, co2eq: 5067.05979 },
].map((r, i) => ({ ...r, key: i, coverage: 'Full Reporting Period' }));

// Public FAQ (text taken from the real site). pub() = a toast-only link to an external resource.
const pub = (text, dest) => `<a data-info="${esc(dest)}">${esc(text)}</a>`;
const FAQ = [
  { q: 'What to do in case I need support?',
    a: `<p>The first step is to understand what type of support you need. Legal/interpretative related issues shall be addressed to the European Commission (DG-CLIMA or DG-MOVE), while those related to THETIS-MRV system will be addressed by EMSA.</p>` },
  { q: 'Where can I get information on the Legal Regulations?',
    a: `<p>A complete repository of information related to the EU MRV regulatory framework can be found in DG-CLIMA's official webpage by using the following link:<br>${pub('Reducing emissions from the shipping sector - European Commission', 'https://climate.ec.europa.eu/eu-action/transport/reducing-emissions-shipping-sector_en')}</p>
       <p>A complete repository of information related to the FuelEU regulatory framework can be found in DG-MOVE's official webpage by using the following link:<br>${pub('Decarbonising maritime transport – FuelEU Maritime - European Commission', 'https://transport.ec.europa.eu/transport-modes/maritime/decarbonising-maritime-transport-fueleu-maritime_en')}</p>` },
  { q: 'Where can I get information on THETIS-MRV system?',
    a: `<p>Training material, including videos demonstrating the use of the system, are available on the following link:<br>${pub('http://emsa.europa.eu/thetis-mrv/thetis-mrv-videos/', 'http://emsa.europa.eu/thetis-mrv/thetis-mrv-videos/')}</p>
       <p>Webinar recordings on ETS and Fuel EU topics are available on the following link:<br>${pub('https://emsa.europa.eu/reducing-emissions/webinars_and_tutorials.html', 'https://emsa.europa.eu/reducing-emissions/webinars_and_tutorials.html')}</p>
       <p><span class="badge-new">NEW</span>FAQ for using THETIS-MRV is available on the following link:<br>${pub('https://emsa.europa.eu/reducing-emissions/webinars_and_tutorials/faq-for-users-thetis-mrv.html', 'https://emsa.europa.eu/reducing-emissions/webinars_and_tutorials/faq-for-users-thetis-mrv.html')}</p>` },
  { q: 'To whom can I address questions on the EU MRV Regulation, EU ETS Directive, or Fuel EU Regulation?',
    a: `<p>Questions related to the EU MRV, EU ETS, or Fuel EU Maritime regulatory framework shall be addressed to:<br>${pub('fitfor55@emsa.europa.eu', 'fitfor55@emsa.europa.eu')}</p>` },
  { q: 'To whom can I address questions on THETIS-MRV system?',
    a: `<p>Questions related to THETIS-MRV shall be sent to EMSA by using the following email address:<br>${pub('maritimesupportservices@emsa.europa.eu', 'maritimesupportservices@emsa.europa.eu')}</p>` },
  { q: 'Where can I get information about the XML interface?',
    a: `<p>The files below were updated on <b>14/09/2026</b> for v12.0.2 and contain the updated schemas for the bulk download and uploads.</p>
       <p>The content of the XML files and the controls processed during the upload are described ${pub('here', 'XML interface documentation')}.</p>
       <p>The XML Schemas and XML examples related to uploads can be find ${pub('here', 'XML upload schemas and examples')}.</p>
       <p>The XML Schema related to downloads can be find ${pub('here', 'XML download schema')}.</p>
       <p>Please note that the system is not supporting web services. The XML files should be generated outside the system and uploaded through the system interface.</p>` },
];

// Message board entries per page (placeholder texts).
const MESSAGES = {
  myfleet: [
    { id: 1, sev: 'info', text: 'Placeholder information message 1.' },
    { id: 2, sev: 'info', text: 'Placeholder information message 2.' },
  ],
  mycompanies: [],
};

const DOCS = {};   // companyId -> [{date, user, entity, type, period, file, description, blob}]

/* ---------- Verifier dashboard (Insights / Emissions) ---------- */
// Figures read from the reference dashboard screenshots. Fleet of 50 vessels.
const FLEET_COUNT = 50;
const DATA_STATUS = { passed: 34, warnings: 10, issues: 6 };   // vessels by data quality
const EU_ETS_SUMMARY = { mrvCo2: 258886.76, etsCo2: 164376.45, eua: 164376.45 };
const EU_ETS_ROWS = [
  ['9356684', 'ALEXANDRA A', 2144.78, 1005.20, 1042.47, 97.11, 985.61, 985.61],
  ['9751092', 'ALIAGA EXPRESS', 0, 0, 0, 0, 0, 0],
  ['9127459', 'ALLEGRI', 963.39, 224.53, 658.66, 80.20, 521.79, 521.79],
  ['9242285', 'AURETTE A', 7217.23, 3369.74, 3587.44, 260.05, 3538.55, 3538.55],
  ['9415959', 'BERNARD A', 6465.18, 1576.04, 2283.87, 2605.26, 4429.55, 4429.55],
  ['9330903', 'CASABLANCA A', 1096.28, 457.99, 412.01, 226.27, 661.27, 661.27],
  ['9226516', 'CINZIA A', 6542.23, 2138.27, 1677.66, 2726.30, 4634.27, 4634.27],
  ['9379387', 'CLARE A', 1786.58, 885.98, 665.40, 235.21, 1010.89, 1010.89],
  ['9126764', 'CORELLI', 3913.35, 1372.79, 1895.93, 644.63, 2278.99, 2278.99],
  ['9337365', 'CRISTINA A', 7649.61, 3563.70, 2568.36, 1517.55, 4583.58, 4583.58],
  ['9238064', 'DANIEL A', 4223.60, 1642.80, 2290.20, 290.61, 2256.71, 2256.71],
  ['9385532', 'DIANE A', 6359.13, 3216.01, 2067.06, 1076.07, 3717.60, 3717.60],
  ['9356600', 'DIONYSSIS A', 0, 0, 0, 0, 0, 0],
  ['9308194', 'EMMA A', 0, 0, 0, 0, 0, 0],
  ['9300659', 'GABRIEL A', 5579.11, 1891.48, 1941.08, 1746.55, 3662.83, 3662.83],
  ['9751107', 'GEMLIK EXPRESS', 19225.69, 7663.34, 7628.91, 3933.24, 11579.47, 11579.47],
  ['9321471', 'GISELE A', 0, 0, 0, 0, 0, 0],
  ['9491850', 'GULBENIZ A', 0, 0, 0, 0, 0, 0],
  ['9305908', 'HILDE A', 8687.25, 3765.69, 2793.31, 2128.26, 5407.76, 5407.76],
  ['9020352', 'INGA A', 0, 0, 0, 0, 0, 0],
  ['9740665', 'IZMIT EXPRESS', 18145.23, 7108.43, 7721.02, 3315.78, 10730.50, 10730.50],
  ['9379351', 'JEAN PIERRE A', 11219.48, 4516.88, 3270.00, 3432.61, 7296.66, 7296.66],
].map(r => ({ imo: r[0], name: r[1], mrvCo2: r[2], co2IntoEu: r[3], co2OutEu: r[4], co2InEu: r[5], etsCo2: r[6], eua: r[7] }));

const FUELEU_ROWS = [
  [2026, '9308182', 'PIERRE A', 18355, 87, 7337, 84.15, -452, 0],
  [2026, '9356684', 'ALEXANDRA A', 7178, 14, 1022, 70.67, 270, 0],
  [2026, '9232151', 'ZEYNEP C', 7206, 20, 1586, 80.13, 182, 0],
  [2026, '9293462', 'Oyku A', 40382, 82, 7308, 88.99, 28, 0],
  [2026, '9372585', 'VERA A', 35082, 109, 9737, 89.20, 15, 0],
  [2026, '9415959', 'BERNARD A', 23463, 58, 5189, 89.21, 7, 0],
  [2026, '9163984', 'TIMUCIN A', 3029, 6, 579, 90.77, -9, 5882],
  [2026, '9242285', 'KAPTAN AYTAC A', 3974, 5, 459, 91.45, -11, 6801],
  [2026, '9127459', 'ALLEGRI', 2829, 7, 565, 91.32, -12, 7880],
  [2026, '9330903', 'CASABLANCA A', 4163, 8, 611, 91.38, -14, 8787],
  [2026, '9379387', 'CLAIRE A', 4326, 9, 779, 91.31, -16, 10765],
  [2026, '9415947', 'WANDA A', 5318, 13, 1187, 91.41, -27, 17273],
  [2026, '9297577', 'KARLA A', 9346, 22, 1962, 90.68, -29, 18755],
  [2026, '9020340', 'MARTINE A', 9237, 20, 1843, 90.91, -32, 20479],
  [2026, '9330939', 'TANGER A', 7264, 17, 1552, 91.56, -38, 24120],
].map(r => ({ year: r[0], imo: r[1], name: r[2], distance: r[3], energy: r[4], wtwCo2eq: r[5], ghgIntensity: r[6], complianceBalance: r[7], penaltyCost: r[8] }));

/* ===================== Helpers ===================== */
const $ = (s, el = document) => el.querySelector(s);
function esc(s) { return String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])); }
const uniq = arr => [...new Set(arr.filter(v => v !== '' && v != null).map(String))].sort();
const isEmpty = v => v == null || v === '' || (Array.isArray(v) ? !v.length : typeof v === 'object' && !v.from && !v.to);
const viewportWidth = () => document.documentElement.clientWidth;
function toast(msg) {
  const t = $('#toast'); t.textContent = msg; t.classList.add('show');
  clearTimeout(toast.t); toast.t = setTimeout(() => t.classList.remove('show'), 1800);
}
// Centred modal dialog: dark title bar with a close ⊗, a body, and a footer of buttons.
function modal(title, bodyHtml, footerHtml) {
  closeMenu();
  document.querySelectorAll('body > .overlay').forEach(o => o.remove());
  const o = document.createElement('div');
  o.className = 'overlay';
  o.innerHTML = `<div class="modal" role="dialog" aria-modal="true" aria-label="${esc(title)}">
    <div class="modal-head"><span>${esc(title)}</span><button class="modal-x" aria-label="Close">⊗</button></div>
    <div class="modal-body">${bodyHtml}</div>
    <div class="modal-foot">${footerHtml}</div></div>`;
  document.body.appendChild(o);
  const close = () => { o.remove(); document.removeEventListener('keydown', onKey); };
  function onKey(e) { if (e.key === 'Escape') close(); }
  o.addEventListener('click', e => { if (e.target === o) close(); });
  o.querySelector('.modal-x').onclick = close;
  document.addEventListener('keydown', onKey);
  return { el: o, close };
}
// "Upload data in bulk" dialog (My Fleet footer). Data types as in the reference photos.
const BULK_TYPES = ['Ship particulars', 'MRV Monitoring Plans', 'FEU Monitoring Plans', 'GHG Emissions',
  'GHG Emissions (large number of voyages/ports)', 'Emission Reports', 'FEU Reports'];
function openBulkUpload() {
  const body = `
    <div class="form-row">
      <label for="bulkType">Data type</label>
      <div class="fr-field"><select id="bulkType">${options(BULK_TYPES, '', false)}</select></div>
    </div>
    <div class="form-row">
      <label for="bulkName">Select file</label>
      <div class="fr-field">
        <span class="help" data-tip="Choose a file in the format that matches the selected data type (CSV, XLS, XML or ZIP).">?</span>
        <input type="text" id="bulkName" readonly placeholder="">
        <button class="btn" id="bulkBrowse">Browse...</button>
        <input type="file" id="bulkFile" class="hidden" accept=".csv,.xls,.xlsx,.xml,.zip">
      </div>
    </div>`;
  const foot = `<button class="btn dark" id="bulkValidate">Validate file</button><button class="btn" id="bulkClose">Close</button>`;
  const m = modal('Upload data in bulk', body, foot);
  let chosen = null;
  const pick = () => $('#bulkFile').click();
  $('#bulkBrowse').onclick = pick;
  $('#bulkName').onclick = pick;
  $('#bulkFile').onchange = e => { chosen = e.target.files[0] || null; $('#bulkName').value = chosen ? chosen.name : ''; };
  $('#bulkValidate').onclick = () => {
    const type = $('#bulkType').value;
    if (!type) return toast('Please select a data type.');
    if (!chosen) return toast('Please select a file to upload.');
    toast(`Validating "${chosen.name}" as ${type}…`);
    setTimeout(() => { m.close(); toast(`File validated: ${chosen.name} (${type}) — no errors found.`); }, 700);
  };
  $('#bulkClose').onclick = m.close;
}
function options(values, current, noEmpty) {
  return (noEmpty ? '' : '<option value=""></option>') +
    values.map(v => `<option${String(v) === String(current) ? ' selected' : ''}>${esc(v)}</option>`).join('');
}
function download(name, blob) {
  const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 1000);
}
const pagerHtml = (page, pages, off = false) => `
  <button data-pg="first" ${off || page <= 1 ? 'disabled' : ''}>«</button>
  <button data-pg="prev" ${off || page <= 1 ? 'disabled' : ''}>‹</button>
  Page <input id="pgInput" value="${page}" ${off ? 'disabled' : ''}> of ${pages}
  <button data-pg="next" ${off || page >= pages ? 'disabled' : ''}>›</button>
  <button data-pg="last" ${off || page >= pages ? 'disabled' : ''}>»</button>
  <button data-pg="refresh">⟳</button>`;

// Show the full text of a value cut off with an ellipsis.
const tip = document.createElement('div');
tip.className = 'tip';
document.body.appendChild(tip);
document.addEventListener('mouseover', e => {
  const el = e.target.closest('[data-tip]');
  if (!el || el.scrollWidth <= el.clientWidth) return tip.classList.remove('show');
  tip.textContent = el.dataset.tip;
  tip.classList.add('show');
  const r = el.getBoundingClientRect();
  tip.style.left = Math.max(8, Math.min(r.left, viewportWidth() - tip.offsetWidth - 8)) + scrollX + 'px';
  tip.style.top = r.bottom + scrollY + 8 + 'px';
});

/* ---------- Dropdown menus ---------- */
function closeMenu() { document.querySelectorAll('body > .menu').forEach(m => m.remove()); }
function placeMenu(m, anchor) {
  // Keep the menu on screen; open submenus to the left when there is no room on the right.
  const r = anchor.getBoundingClientRect();
  const left = Math.max(8, Math.min(r.left, viewportWidth() - m.offsetWidth - 8));
  m.style.left = left + scrollX + 'px';
  m.style.top = r.bottom + scrollY + 'px';
  if (left + m.offsetWidth + 160 > viewportWidth()) m.classList.add('flip');
}
function popup(anchor, html, onPick) {
  closeMenu();
  const m = document.createElement('div');
  m.className = 'menu';
  m.innerHTML = html;
  document.body.appendChild(m);
  placeMenu(m, anchor);
  const items = m.querySelectorAll(':scope > .item');
  const open = it => items.forEach(x => x.classList.toggle('open', x === it));
  items.forEach(it => it.onmouseenter = () => open(it));
  m.addEventListener('click', e => {
    e.stopPropagation();
    const it = e.target.closest('[data-go]');
    if (!it) return open(e.target.closest('.item'));   // touch: tap opens the submenu
    closeMenu();
    onPick(it.dataset.go, it);
  });
}
// Checkbox list for multi-select filters; stays open while ticking values.
function openMulti(field, f, S) {
  closeMenu();
  const values = f.options();
  const m = document.createElement('div');
  m.className = 'menu boundlist';
  const draw = () => {
    const cur = S.filters[f.id] || [];
    m.innerHTML = ['All', 'None', ...values].map(v => {
      const on = v === 'All' ? cur.length === values.length : cur.includes(v);
      return `<div class="bl-item${on ? ' sel' : ''}" data-v="${esc(v)}"><span class="chk"></span>${esc(v)}</div>`;
    }).join('');
  };
  draw();
  m.style.width = field.offsetWidth + 'px';
  document.body.appendChild(m);
  placeMenu(m, field);
  m.addEventListener('click', e => {
    e.stopPropagation();
    const v = e.target.closest('[data-v]')?.dataset.v;
    if (!v) return;
    const cur = S.filters[f.id] || [];
    const next = v === 'All' ? values : v === 'None' ? [] : cur.includes(v) ? cur.filter(x => x !== v) : [...cur, v];
    S.filters[f.id] = values.filter(x => next.includes(x));
    field.textContent = [...S.filters[f.id]].sort().join(', ');
    draw();
  });
}
document.addEventListener('click', () => {
  closeMenu();
  document.querySelectorAll('header.top').forEach(h => h.classList.remove('navopen'));
});

/* ===================== Exports ===================== */
const colText = c => c.text || c.label;
const colValue = (c, r) => c.value ? c.value(r) : r[c.key] ?? '';
function exportCsv(cols, rows, name) {
  const lines = [cols.map(colText), ...rows.map(r => cols.map(c => colValue(c, r)))]
    .map(l => l.map(v => `"${String(v).replace(/"/g, '""')}"`).join(','));
  download(name, new Blob(['﻿' + lines.join('\r\n')], { type: 'text/csv' }));
}
function exportXls(cols, rows, name) {
  const tr = (cells, tag) => '<tr>' + cells.map(v => `<${tag}>${esc(v)}</${tag}>`).join('') + '</tr>';
  const html = `<html><head><meta charset="utf-8"></head><body><table border="1">${tr(cols.map(colText), 'th')}${
    rows.map(r => tr(cols.map(c => colValue(c, r)), 'td')).join('')}</table></body></html>`;
  download(name, new Blob([html], { type: 'application/vnd.ms-excel' }));
}

/* ===================== Message boards ===================== */
const SEVERITIES = [['all', 'All'], ['info', 'Info'], ['warn', 'Warning'], ['err', 'Error']];
const ICONS = {
  info: '<svg viewBox="0 0 16 16"><path d="M8 7v6M8 3.5v.5"/></svg>',
  warn: '<svg viewBox="0 0 16 16"><path d="M8 2L1.5 14h13zM8 6.5v3.5M8 12v.2"/></svg>',
  err: '<svg viewBox="0 0 16 16"><circle cx="8" cy="8" r="6"/><path d="M3.8 12.2l8.4-8.4"/></svg>',
};
const mbState = { open: false, filter: 'all' };

function messageBoardHtml(pid) {
  const msgs = MESSAGES[pid] || [];
  const count = s => msgs.filter(m => s === 'all' || m.sev === s).length;
  const shown = msgs.filter(m => mbState.filter === 'all' || m.sev === mbState.filter);
  return `
  <section class="mb${mbState.open ? ' open' : ''}">
    <div class="mb-head">
      <button class="mb-toggle" id="mbToggle" aria-label="Show or hide messages"><span class="chev"></span></button>
      <span class="mb-title" id="mbTitle">Message Boards</span>
      ${SEVERITIES.map(([s, l]) => `<button class="mb-pill ${s}${mbState.filter === s ? ' on' : ''}" data-sev="${s}">${ICONS[s] || ''}${l}<span class="cnt">${count(s)}</span></button>`).join('')}
      <span class="mb-tools">
        <button class="btn" id="alertHistory">Alert history</button>
        ${msgs.length ? '<button class="btn" id="dismissSel">Dismiss selected</button>' : ''}
      </span>
    </div>
    <div class="mb-body">${shown.map(m => `
      <div class="mb-row ${m.sev}">
        <input type="checkbox" class="mb-chk" data-id="${m.id}" aria-label="Select message">${ICONS[m.sev]}
        <span class="mb-text">${esc(m.text)}</span>
        <button class="mb-x" data-id="${m.id}" aria-label="Dismiss">×</button>
      </div>`).join('') || '<div class="mb-empty">No messages.</div>'}
    </div>
  </section>`;
}
function bindMessageBoard(pid) {
  const toggle = () => { mbState.open = !mbState.open; route(); };
  $('#mbToggle').onclick = toggle;
  $('#mbTitle').onclick = toggle;
  document.querySelectorAll('.mb-pill').forEach(p => p.onclick = () => { mbState.filter = p.dataset.sev; mbState.open = true; route(); });
  $('#alertHistory').onclick = () => toast('No alerts in the history.');
  const dismiss = ids => {
    MESSAGES[pid] = MESSAGES[pid].filter(m => !ids.includes(m.id));
    route();
    toast(ids.length === 1 ? 'Message dismissed.' : `${ids.length} messages dismissed.`);
  };
  $('#dismissSel')?.addEventListener('click', () => {
    const ids = [...document.querySelectorAll('.mb-chk:checked')].map(c => +c.dataset.id);
    if (ids.length) return dismiss(ids);
    mbState.open = true; route();
    toast('Tick the messages you want to dismiss.');
  });
  document.querySelectorAll('.mb-x').forEach(b => b.onclick = () => dismiss([+b.dataset.id]));
}

/* ===================== List pages (My Fleet, My Companies) ===================== */
const fText = (id, label, match) => ({ id, label, type: 'text', match });
const fSelect = (id, label, options, match, def) => ({ id, label, type: 'select', options, match, def });
const fMulti = (id, label, options, match) => ({ id, label, type: 'multi', options, match });
const fRange = (id, label, match) => ({ id, label, type: 'range', match });
const eq = key => (r, v) => String(r[key] ?? '') === v;
const prefixed = key => (r, v) => r[key] === 'MRV: ' + v;
const mrv = v => v ? 'MRV: ' + v : '';
const imoMatch = (r, v) => r.imo.includes(v.trim());

const LIST_PAGES = {
  myfleet: {
    data: () => SHIPS,
    sort: { col: null, dir: 1 },
    selected: -1,
    filters: [
      [fText('imo', 'IMO Number', imoMatch), fSelect('type', 'Ship type', () => SHIP_TYPES, eq('type')),
       fSelect('company', 'Company', () => uniq(SHIPS.map(s => s.companyName)), eq('companyName')), fSelect('alert', 'Alert', () => [], eq('alert'))],
      [fSelect('name', 'Ship Name', () => uniq(SHIPS.map(s => s.name)), eq('name')), fSelect('flag', 'Flag', () => uniq(SHIPS.map(s => s.flag)), eq('flag')),
       fSelect('verifier', 'Verifier', () => uniq(SHIPS.map(s => s.verifier)), eq('verifier')),
       fSelect('inFleet', 'In Fleet', () => ['Both', 'Yes', 'No'], (r, v) => v === 'Both' || r.inFleet === (v === 'Yes'), 'Both')],
      [fSelect('er', 'MRV ER Status', () => ER_STATUSES, eq('er')), fSelect('vr', 'MRV VR Status', () => VR_STATUSES, prefixed('vr')),
       fSelect('mp', 'MRV MP Status', () => MP_STATUSES, prefixed('mp')),
       fRange('gt', 'Gross Tonnage', (r, v) => r.gt != null && (!v.from || r.gt >= +v.from) && (!v.to || r.gt <= +v.to))],
      [fSelect('feuRp', 'FEU RP Status', () => FEU_STATUSES, eq('feuRp')), fSelect('feuVr', 'FEU VR Status', () => VR_STATUSES, eq('feuVr')),
       fSelect('feuMp', 'FEU MP Status', () => MP_STATUSES, eq('feuMp'))],
      [fMulti('period', 'Reporting Period', () => PERIODS, (r, v) => v.includes(String(r.period))),
       fSelect('doc', 'DoC Status', () => DOC_STATUSES, eq('doc')), fSelect('scope', 'Legal scope', () => SCOPES, (r, v) => r.scope.split(', ').includes(v))],
    ],
    cols: [
      { key: 'imo', label: 'IMO' },
      { key: 'alert', label: 'Alert' },
      { key: 'name', label: 'Name', tip: true, wide: true },
      { key: 'flag', label: 'Flag', html: r => flag(r.flag) },
      { key: 'type', label: 'Ship Type', tip: true },
      { key: 'mp', label: 'MP Status', tip: true },
      { key: 'report', label: 'Report Status', tip: true, wide: true },
      { key: 'vr', label: 'VR Status', tip: true },
      { key: 'period', label: 'Reporting Period', html: r => r.period ? r.period + (r.periodNote ? `<br>(${esc(r.periodNote)})` : '') : '',
        value: r => r.period ? r.period + (r.periodNote ? ` (${r.periodNote})` : '') : '' },
      { key: 'verifier', label: 'Verifier', html: r => esc(mrv(r.verifier)), value: r => mrv(r.verifier) },
      { key: 'companyName', label: 'Company', tip: true, wide: true, html: r => esc(mrv(r.companyName)), value: r => mrv(r.companyName) },
    ],
    actions: openShipActions,
    footer: () => `
      <div class="pagebtns">
        <button class="btn" id="addShip">Add Ship</button>
        <span><button class="btn" id="bulkDl">Download data in bulk</button><button class="btn" id="bulkUl">Upload data in bulk</button></span>
      </div>`,
    bindFooter: (P, rows) => {
      $('#addShip').onclick = openAddShip;
      $('#bulkDl').onclick = () => exportCsv(P.cols, rows, 'myfleet.csv');
      $('#bulkUl').onclick = openBulkUpload;
    },
  },
  mycompanies: {
    data: () => ROWS,
    flatSearch: true,
    sort: { col: 'period', dir: -1 },
    selected: 0,
    filters: [
      [fText('imo', 'IMO Number', imoMatch), fSelect('alert', 'Alert', () => [], eq('alert'))],
      [fSelect('company', 'Company', () => uniq(ROWS.map(r => r.company)), eq('company')), fSelect('country', 'Country', () => uniq(ROWS.map(r => r.country)), eq('country'))],
      [fSelect('cer', 'CER Status', () => uniq(ROWS.map(r => r.cer)), eq('cer')), fSelect('cvr', 'CVR Status', () => uniq(ROWS.map(r => r.cvr)), eq('cvr'))],
      [fSelect('verifier', 'Verifier', () => uniq(ROWS.map(r => r.verifier)), eq('verifier')),
       fSelect('period', 'Reporting Period', () => uniq(ROWS.map(r => r.period)).reverse(), eq('period'))],
      [fSelect('ms', 'Attributed to MS', () => uniq(ROWS.map(r => r.ms)), eq('ms'))],
    ],
    cols: [
      { key: 'imo', label: 'IMO Number' },
      { key: 'alert', label: 'Alert' },
      { key: 'company', label: 'Company', tip: true, wide: true },
      { key: 'country', label: 'Country', html: r => flag(r.country) },
      { key: 'ships', label: 'Ships' },
      { key: 'shipsErs', label: 'Ships ERs' },
      { key: 'cer', label: 'CER Status', tip: true, wide: true },
      { key: 'cvr', label: 'CVR Status' },
      { key: 'period', label: 'Reporting Period' },
      { key: 'co2', label: 'CO<sub>2eq</sub> emissions<br>[m tonnes]', text: 'CO2eq emissions [m tonnes]' },
      { key: 'verifier', label: 'Verifier' },
      { key: 'ms', label: 'Attributed to MS', html: r => flag(r.ms) },
    ],
    actions: openCompanyActions,
  },
  emissionReport: {   // public GHG Emission Report
    data: () => REPORT,
    public: true,
    sort: { col: 'imo', dir: 1 },
    selected: -1,
    filters: [
      [fText('imo', 'IMO Number', imoMatch),
       fSelect('coverage', 'Report Coverage', () => ['Full Reporting Period', 'Partial Reporting Period'], eq('coverage'), 'Full Reporting Period')],
      [fSelect('name', 'Ship Name', () => uniq(REPORT.map(r => r.name)), eq('name'))],
      [fSelect('period', 'Reporting Period', () => uniq(REPORT.map(r => r.period)).reverse(), eq('period'))],
      [fSelect('type', 'Ship type', () => SHIP_TYPES, eq('type'))],
    ],
    cols: [
      { key: 'imo', label: 'IMO' },
      { key: 'name', label: 'Name', tip: true, wide: true },
      { key: 'type', label: 'Ship Type', tip: true },
      { key: 'company', label: 'Company', tip: true, wide: true },
      { key: 'period', label: 'RP' },
      { key: 'co2', label: 'Total CO<sub>2</sub> emissions<br>[m tonnes]', text: 'Total CO2 emissions [m tonnes]' },
      { key: 'co2eq', label: 'Total CO<sub>2eq</sub> emissions<br>[m tonnes]', text: 'Total CO2eq emissions [m tonnes]' },
    ],
    actions: (btn, r) => popup(btn,
      '<div class="item" data-go="ship">Ship details</div><div class="item" data-go="report">Emission report details</div>',
      (go, it) => toast(`${it.textContent} — ${r.name} (${r.period})`)),
  },
};

const filterDefaults = P => Object.fromEntries(P.filters.flat().filter(f => f.def != null).map(f => [f.id, f.def]));
const state = { role: 'company', lists: {}, pageSize: 10, tab: 'company', editingVerifier: false, mpEdit: null, mpSub: null, faqOpen: 0, verifier: { year: '2026', eua: 86 }, calc: null, quality: null };
for (const [pid, P] of Object.entries(LIST_PAGES))
  state.lists[pid] = { filters: filterDefaults(P), applied: filterDefaults(P), sort: { ...P.sort }, page: 1, selected: P.selected };

function listRows(P, S) {
  let rows = P.data().filter(r => P.filters.flat().every(f => isEmpty(S.applied[f.id]) || f.match(r, S.applied[f.id])));
  const { col, dir } = S.sort;
  if (col) rows = [...rows].sort((a, b) => {
    const x = a[col], y = b[col];
    if (x == null || x === '') return 1;
    if (y == null || y === '') return -1;
    return (x > y ? 1 : x < y ? -1 : 0) * dir;
  });
  return rows;
}

function filterFieldHtml(f, v) {
  let input;
  if (f.type === 'text') input = `<input data-f="${f.id}" value="${esc(v)}">`;
  else if (f.type === 'select') input = `<select data-f="${f.id}">${options(f.options(), v, f.def != null)}</select>`;
  else if (f.type === 'multi') input = `<div class="multi" tabindex="0" role="button" data-f="${f.id}">${esc([...(v || [])].sort().join(', '))}</div>`;
  else input = `<span class="range">${[['from', 'From'], ['to', 'To']].map(([p, ph]) => `
    <span class="spin"><input type="number" min="0" data-f="${f.id}" data-part="${p}" placeholder="${ph}" value="${esc(v?.[p])}">
      <span class="arrows"><button type="button" tabindex="-1" data-step="1" aria-label="Up"></button><button type="button" tabindex="-1" data-step="-1" aria-label="Down"></button></span></span>`).join('')}</span>`;
  return `<div class="f"><label>${f.label}</label>${input}</div>`;
}
const cellHtml = (c, r) => `<td${c.wide ? ' class="wide"' : ''} data-label="${esc(colText(c))}"${c.tip ? ` data-tip="${esc(colValue(c, r))}"` : ''}>${
  c.html ? c.html(r) : esc(r[c.key])}</td>`;

function renderListPage(pid) {
  const P = LIST_PAGES[pid], S = state.lists[pid];
  const all = listRows(P, S);
  const pages = Math.max(1, Math.ceil(all.length / state.pageSize));
  S.page = Math.min(S.page, pages);
  const from = (S.page - 1) * state.pageSize;
  const rows = all.slice(from, from + state.pageSize);

  $('#view').innerHTML = `
  ${P.public ? '' : messageBoardHtml(pid)}
  <section class="search${P.flatSearch ? ' flat' : ''}">
    <div class="grid">${P.filters.map(col => `<div class="col">${col.map(f => filterFieldHtml(f, S.filters[f.id])).join('')}</div>`).join('')}</div>
    <div class="actions">
      <button class="btn" id="doSearch">Search</button>
      <button class="btn split" id="doFilter">Filter<i></i></button>
      <button class="btn" id="doReset">Reset</button>
    </div>
  </section>

  <div class="tablewrap">
    <table class="grid rtable g-${pid}">
      <colgroup><col class="c-act">${P.cols.map(c => `<col class="c-${c.key}">`).join('')}</colgroup>
      <thead><tr><th class="nosort"></th>${P.cols.map(c => `<th data-col="${c.key}">${c.label}${
        S.sort.col === c.key ? `&nbsp;<span class="arrow">${S.sort.dir < 0 ? '↓' : '↑'}</span>` : ''}</th>`).join('')}</tr></thead>
      <tbody>${rows.map(r => `
        <tr data-key="${r.key}"${r.key === S.selected ? ' class="sel"' : ''}>
          <td class="act"><button class="actbtn split" data-act="${r.key}">Actions<i></i></button></td>
          ${P.cols.map(c => cellHtml(c, r)).join('')}
        </tr>`).join('') || `<tr class="empty"><td colspan="${P.cols.length + 1}" class="none">No records found!</td></tr>`}
      </tbody>
    </table>
    <div class="pager">
      ${pagerHtml(S.page, pages)}
      <a class="exp" data-export="pdf">PDF</a><a class="exp" data-export="xls">XLS</a><a class="exp" data-export="csv">CSV</a>
      <span class="right">${all.length ? `Displaying ${from + 1} - ${from + rows.length} of ${all.length}` : 'No data to display'}</span>
    </div>
  </div>
  ${P.footer ? P.footer() : ''}`;

  if (!P.public) bindMessageBoard(pid);
  const view = $('#view');
  const rerender = () => { readFilters(); renderListPage(pid); };
  // Keep typed-but-not-searched values when the page re-renders (sorting, paging, row selection).
  const readFilters = () => {
    for (const f of P.filters.flat()) {
      if (f.type === 'range') S.filters[f.id] = { from: $(`[data-f="${f.id}"][data-part="from"]`, view).value, to: $(`[data-f="${f.id}"][data-part="to"]`, view).value };
      else if (f.type !== 'multi') S.filters[f.id] = $(`[data-f="${f.id}"]`, view).value;
    }
  };
  const search = () => { readFilters(); S.applied = structuredClone(S.filters); S.page = 1; renderListPage(pid); };
  $('#doSearch').onclick = search;
  $('#doFilter').onclick = search;
  $('#doReset').onclick = () => { S.filters = filterDefaults(P); S.applied = filterDefaults(P); S.page = 1; renderListPage(pid); };
  view.querySelectorAll('.search input').forEach(i => i.onkeydown = e => { if (e.key === 'Enter') search(); });
  view.querySelectorAll('.multi').forEach(el => {
    const f = P.filters.flat().find(x => x.id === el.dataset.f);
    el.onclick = e => { e.stopPropagation(); openMulti(el, f, S); };
    el.onkeydown = e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); e.stopPropagation(); openMulti(el, f, S); } };
  });
  view.querySelectorAll('.spin button').forEach(b => b.onclick = () => {
    const i = b.closest('.spin').querySelector('input');
    i.value = Math.max(0, (+i.value || 0) + +b.dataset.step);
  });

  view.querySelectorAll('th[data-col]').forEach(th => th.onclick = () => {
    const col = th.dataset.col;
    S.sort = { col, dir: S.sort.col === col ? -S.sort.dir : 1 };
    rerender();
  });
  view.querySelectorAll('tbody tr[data-key]').forEach(tr => tr.onclick = () => { S.selected = +tr.dataset.key; rerender(); });
  view.querySelectorAll('.actbtn').forEach(b => b.onclick = e => {
    e.stopPropagation();
    S.selected = +b.dataset.act;
    view.querySelectorAll('tbody tr').forEach(tr => tr.classList.toggle('sel', +tr.dataset.key === S.selected));
    P.actions(b, P.data()[S.selected]);
  });
  view.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => {
    const p = { first: 1, prev: S.page - 1, next: S.page + 1, last: pages, refresh: S.page }[b.dataset.pg];
    S.page = Math.max(1, Math.min(pages, p)); rerender();
  });
  $('#pgInput').onchange = e => { S.page = Math.max(1, Math.min(pages, +e.target.value || 1)); rerender(); };
  view.querySelectorAll('[data-export]').forEach(a => a.onclick = () => {
    const type = a.dataset.export;
    if (type === 'pdf') window.print();
    else if (type === 'xls') exportXls(P.cols, all, `${pid}.xls`);
    else exportCsv(P.cols, all, `${pid}.csv`);
  });
  P.bindFooter?.(P, all);
}

function openCompanyActions(btn, row) {
  const c = COMPANIES[row.imo];
  const hasCer = !!row.cer;
  const submitted = hasCer && row.cer !== 'Draft';
  popup(btn, `
    <div class="item">Company <span>›</span>
      <div class="menu sub">
        <div class="item" data-go="edit">Edit</div>
        <div class="item" data-go="ships">Ships</div>
        <div class="item" data-go="shipsers">Ships ERs</div>
      </div>
    </div>
    <div class="item${hasCer ? '' : ' disabled'}">Company Emission Report <span>›</span>
      ${hasCer ? `<div class="menu sub">
        <div class="item" data-go="cer-view">View</div>
        <div class="item" data-go="cer-history">History</div>
      </div>` : ''}
    </div>
    <div class="item${submitted ? '' : ' disabled'}"${submitted ? ' data-go="download"' : ''}>Download</div>`,
  (go, it) => {
    if (go === 'edit') location.hash = `#private/mycompanies/company/${c.id}/company`;
    else if (go === 'download') exportCsv(LIST_PAGES.mycompanies.cols, [row], `${c.imo}-${row.period}.csv`);
    else toast(`${it.textContent.trim()} — ${c.name} (${row.period ?? '-'})`);
  });
}

// Menu groups as in the reference photos. Only the MRV Monitoring Plan submenu (Edit, Clone, Delete) is visible
// there; the other submenu items are placeholders.
function openShipActions(btn, s) {
  const sub = items => `<div class="menu sub">${items.map(([go, label]) => `<div class="item" data-go="${go}">${label}</div>`).join('')}</div>`;
  const crud = p => [[`${p}-edit`, 'Edit'], [`${p}-clone`, 'Clone'], [`${p}-delete`, 'Delete']];
  const asg = s._assignments || [];
  // Gerçek MRV-TR filo işlemleri (yalnız gerçek gemi satırında; backend bağlı)
  const real = s._imo ? `
    <div class="item" data-go="mrv-assign">Doğrulayıcı ata</div>
    ${asg.length ? `<div class="item">Atamayı bitir <span>›</span>${sub(asg.map(a => [`mrv-unassign:${a.regime}`, `${esc(a.verifierName)} (${a.regime})`]))}</div>` : ''}
    <div class="item" data-go="mrv-release">Sorumluluğu bırak</div>
    <div class="sep"></div>` : '';
  popup(btn, `${real}
    <div class="item">Ship <span>›</span>${sub([['ship-edit', 'Edit'], ['ship-view', 'View']])}</div>
    <div class="item">MRV Monitoring Plan <span>›</span>${sub(crud('mp'))}</div>
    <div class="item">MRV Emission Report <span>›</span>${sub([['er-edit', 'Edit'], ['er-delete', 'Delete']])}</div>
    <div class="item">FEU Monitoring Plan <span>›</span>${sub(crud('feu'))}</div>
    <div class="item">Download <span>›</span>${sub([['dl-mp', 'Monitoring plan'], ['dl-csv', 'Ship data (CSV)']])}</div>`,
  async (go, it) => {
    // --- gerçek backend işlemleri (atama/dönem değişince erişim değişir) ---
    if (go === 'mrv-assign') return openAssignVerifier(s);
    if (go === 'mrv-release') {
      if (!confirm(`Sorumluluğu bırak — ${s.name}? Gemi filodan düşer, aktif atamalar kapanır.`)) return;
      try { await api.releaseShip(s._imo); await reloadFleet(); toast('Sorumluluk bırakıldı'); } catch (e) { toast((e && e.message) || 'Hata'); }
      return;
    }
    if (go.indexOf('mrv-unassign:') === 0) {
      try { await api.unassignVerifier(s._imo, go.split(':')[1]); await reloadFleet(); toast('Atama bitirildi'); } catch (e) { toast((e && e.message) || 'Hata'); }
      return;
    }
    // Ship > Edit/View → gemi detay sayfası (Sefer/Liman/Yıllık emisyonları)
    if (go === 'ship-edit' || go === 'ship-view') {
      const id = s._imo || s.imo;
      if (id) { location.hash = `#private/myfleet/ship/${encodeURIComponent(id)}/edit`; return; }
    }
    // --- prototip (ilgili milestone'da gerçeğe dönecek) ---
    const label = `${it.closest('.sub').parentElement.firstChild.textContent.trim()} › ${it.textContent}`;
    if (go === 'mp-edit') location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`;
    else if (go === 'dl-csv') exportCsv(LIST_PAGES.myfleet.cols, [s], `${s.imo}.csv`);
    else if (go.endsWith('-delete') && !confirm(`${label} — ${s.name}?`)) return;
    else toast(`${label} — ${s.name}`);
  });
}

/* ===================== Gemi detay (My Fleet → Actions → Ship → Edit) — THETIS gemi sayfası =====================
   Sefer/Liman emisyonları girişi + toplu CSV yükleme BURADA (rapor bu veriden toplulaştırılır). */
const SHIP_TABS = [
  ['ship', 'Ship'], ['company', 'Company'], ['verifier', 'Verifier'],
  ['voyage', 'Voyage emissions'], ['port', 'Port emissions'], ['annual', 'Annual emissions'],
  ['figures', 'Voyage figures'], ['publication', 'Publication of information'], ['docs', 'Docs'],
];

function renderShipEdit(imo, tab) {
  const s = SHIPS.find(x => x._imo === imo || x.imo === imo);
  if (!s) { $('#view').innerHTML = messageBoardHtml('myfleet') + '<div class="placeholder">Ship not found.</div>'; bindMessageBoard('myfleet'); return; }
  tab = SHIP_TABS.some(([k]) => k === tab) ? tab : 'voyage';
  $('#view').innerHTML = `${messageBoardHtml('myfleet')}
  <section class="detail">
    <div class="bar">
      <button class="btn" id="toFleet">MyFleet</button>
      <button class="btn dark" id="shipBtn">Ship</button>
      <button class="btn split" id="mpMenu">Monitoring Plan<i></i></button>
      <button class="btn split" id="erMenu">Emission Report<i></i></button>
      <span class="right">
        <button class="btn" id="dlBtn">Download</button>
        <button class="btn" id="printBtn">Print to PDF</button>
        <button class="btn" id="histBtn">Data history</button>
      </span>
    </div>
    <div class="summary mp">
      ${field('IMO', s.imo)}${field('Name', s.name)}${field('MRV MP status', '—')}
      ${field('Ship type', s.type || '')}${fieldHtml('Flag', flag(s.flag))}${field('MRV ER status', '—')}
    </div>
    <div class="tabs mp-tabs">${SHIP_TABS.map(([k, l]) => `<button data-stab="${k}"${k === tab ? ' class="active"' : ''}>${esc(l)}</button>`).join('')}</div>
    <div id="shipTab"><span class="l">loading…</span></div>
  </section>`;
  bindMessageBoard('myfleet');
  $('#toFleet').onclick = () => { location.hash = '#private/myfleet'; };
  $('#printBtn').onclick = () => window.print();
  $('#dlBtn').onclick = () => toast('Download — ' + s.name);
  $('#histBtn').onclick = () => toast('Data history — ' + s.name);
  $('#mpMenu').onclick = e => { e.stopPropagation(); popup(e.currentTarget, '<div class="item" data-go="mp">MRV Monitoring Plan</div>', () => { location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`; }); };
  $('#erMenu').onclick = e => { e.stopPropagation(); popup(e.currentTarget, '<div class="item" data-go="er">MRV Emission Report</div>', () => { location.hash = '#private/ereports'; }); };
  $('#view').querySelectorAll('[data-stab]').forEach(b => b.onclick = () => { location.hash = `#private/myfleet/ship/${encodeURIComponent(imo)}/edit/${b.dataset.stab}`; });
  renderShipTab(imo, tab);
}

async function renderShipTab(imo, tab) {
  const box = document.getElementById('shipTab'); if (!box) return;
  const s = SHIPS.find(x => x._imo === imo || x.imo === imo) || {};
  // Bilgi sekmeleri
  if (tab === 'ship') { box.innerHTML = `<div class="summary" style="margin-top:10px">${field('IMO', s.imo)}${field('Name', s.name)}${field('Ship type', s.type || '')}${fieldHtml('Flag', flag(s.flag))}</div>`; return; }
  if (tab === 'company') { box.innerHTML = `<div class="summary" style="margin-top:10px">${field('Company', s.companyName || '')}</div>`; return; }
  if (tab === 'verifier') { box.innerHTML = `<div class="summary" style="margin-top:10px">${field('Verifier', s.verifier || '—')}</div>`; return; }
  if (tab === 'figures' || tab === 'publication' || tab === 'docs') { box.innerHTML = '<div class="placeholder">This section is not implemented yet.</div>'; return; }

  // Emisyon veri sekmeleri (gerçek backend) — rapor bu kayıtlardan toplulaştırılır
  box.innerHTML = '<span class="l">loading…</span>';
  let voyages;
  try { voyages = (await api.shipVoyages(imo)).voyages || []; }
  catch (e) { box.innerHTML = '<div class="placeholder">Could not load emissions: ' + esc((e && e.message) || e) + '</div>'; return; }

  const isPort = v => (v.fuels || []).length > 0 && (v.fuels || []).every(f => f.category === 'Within port');
  if (tab === 'annual') { box.innerHTML = annualEmissionsHtml(voyages); return; }
  const portTab = tab === 'port';
  const rows = voyages.filter(v => portTab ? isPort(v) : !isPort(v));
  box.innerHTML = emissionsTabHtml(rows, portTab);
  bindShipVoyageTab(imo, tab);
}

function emissionsTabHtml(voyages, portTab) {
  const kind = portTab ? 'Port' : 'Voyage';
  const addLabel = portTab ? 'Add Port emission' : 'Add Voyage emission';
  const upLabel = portTab ? 'Upload file of port emissions' : 'Upload file of voyage emissions';
  const yrOpts = ['2024', '2025', '2026', '2027', '2028'].map(y => `<option${y === '2026' ? ' selected' : ''}>${y}</option>`).join('');
  const buttons = `
    <div style="display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:12px">
      <button class="btn dark" data-sv="add">${addLabel}</button>
      <button class="btn dark" data-sv="upload">${upLabel}</button>
      <label class="l" style="margin-left:6px">ETS year <select id="svYear">${yrOpts}</select></label>
      <button class="btn" data-sv="template">Sample CSV</button>
      <input type="file" id="svFile" accept=".csv,text/csv" style="display:none">
    </div>
    <div id="svMsg" class="l" style="margin-top:8px;min-height:16px"></div>`;
  if (!voyages.length) {
    return `<div style="background:#fcfbe8;border:1px solid #e6e2ac;color:#6b6a32;padding:10px 12px;border-radius:3px">No ${kind} emissions have been added</div>${buttons}`;
  }
  const rec = (v, r) => { const x = (v.records || []).find(c => c.regime === r); return x ? num(x.total) : '—'; };
  const dt = (d, tm) => esc(fmtDMY(d) + (tm ? ' ' + tm : ''));
  const company = (CURRENT_ME && CURRENT_ME.organizationName) || '';
  const body = voyages.map(v => `<tr>
      <td>${esc((v.departureDate || '').slice(0, 4))}</td>
      <td class="l">${esc(v.departurePort || '')}</td><td class="l">${dt(v.departureDate, v.departureTime)}</td>
      <td class="l">${esc(v.arrivalPort || '')}</td><td class="l">${dt(v.arrivalDate, v.arrivalTime)}</td>
      <td>${rec(v, 'Mrv')}</td><td class="l">${esc(company)}</td></tr>`).join('');
  return `<div class="tablewrap"><table class="calc" style="margin-top:10px">
      <thead><tr><th>Reporting period</th><th class="l">Departure</th><th class="l">ATD</th><th class="l">Arrival</th><th class="l">ATA</th><th>CO₂eq emissions [t]</th><th class="l">Company</th></tr></thead>
      <tbody>${body}</tbody></table></div>${buttons}`;
}
// ISO tarihi (YYYY-MM-DD) → DD-MM-YYYY (THETIS gösterimi)
function fmtDMY(d) { const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(d || ''); return m ? `${m[3]}-${m[2]}-${m[1]}` : (d || ''); }

function bindShipVoyageTab(imo, tab) {
  const year = () => +($('#svYear') ? $('#svYear').value : 2026);
  const msg = () => document.getElementById('svMsg');
  $('#view').querySelectorAll('[data-sv]').forEach(b => {
    const k = b.dataset.sv;
    if (k === 'add') b.onclick = () => openVoyageForm(imo, tab === 'port');
    else if (k === 'upload') b.onclick = () => { const fi = document.getElementById('svFile'); if (fi) fi.click(); };
    else if (k === 'template') b.onclick = () => {
      const sample = 'departurePort;arrivalPort;departureDate;arrivalDate;distanceNm;fuelKey;mass;category\n'
        + 'BRSSZ;NLRTM;2026-03-01;2026-03-04;6000;HFO;520;non-EU→EU\n'
        + 'NLRTM;BRSSZ;2026-04-01;2026-04-05;6000;MDO;200;EU–EU\n';
      const a = document.createElement('a');
      a.href = URL.createObjectURL(new Blob([sample], { type: 'text/csv;charset=utf-8' }));
      a.download = 'sefer-emisyonlari-ornek.csv'; a.click();
    };
  });
  const fi = document.getElementById('svFile');
  if (fi) fi.onchange = async () => {
    const f = fi.files && fi.files[0]; if (!f) return;
    msg().textContent = 'yükleniyor…';
    try {
      const text = await f.text();
      const r = await api.uploadVoyages(imo, text, year(), false);
      msg().innerHTML = `<span class="ok">✓ ${r.created} kayıt yüklendi</span>`
        + (r.failed ? ` — ${r.failed} satır atlandı: ${esc((r.errors || []).slice(0, 3).join('; '))}` : '');
      toast(r.created + ' emisyon kaydı yüklendi');
      renderShipTab(imo, tab);
    } catch (e) { msg().innerHTML = '<span class="bad">✗ ' + esc((e && e.message) || e) + '</span>'; }
    finally { fi.value = ''; }
  };
}

/* ---- THETIS "Voyage emissions" akışı: çok sekmeli sefer formu + içte Add voyage emissions + iki Save ---- */
const VF_TABS = [['voyage', 'Voyage'], ['sea', 'Time at sea'], ['dist', 'Distance travelled'], ['cargo', 'Cargo and transport work'], ['co2', 'CO₂eq Emissions'], ['ccs', 'CCS and CCU']];
const VF_COUNTRIES = [
  { c: 'BR', n: 'Brazil', eea: false }, { c: 'TR', n: 'Türkiye', eea: false }, { c: 'US', n: 'United States', eea: false },
  { c: 'EG', n: 'Egypt', eea: false }, { c: 'CN', n: 'China', eea: false }, { c: 'SG', n: 'Singapore', eea: false },
  { c: 'NL', n: 'Netherlands (EEA State)', eea: true }, { c: 'PT', n: 'Portugal (EEA State)', eea: true }, { c: 'DE', n: 'Germany (EEA State)', eea: true },
  { c: 'ES', n: 'Spain (EEA State)', eea: true }, { c: 'IT', n: 'Italy (EEA State)', eea: true }, { c: 'FR', n: 'France (EEA State)', eea: true },
  { c: 'GR', n: 'Greece (EEA State)', eea: true }, { c: 'NO', n: 'Norway (EEA State)', eea: true },
];
function vfCategory(VF) {
  const d = VF_COUNTRIES.find(x => x.c === VF.dep.country), a = VF_COUNTRIES.find(x => x.c === VF.arr.country);
  if (!d || !a) return 'EU–EU';
  if (VF.dep.port && VF.dep.port === VF.arr.port) return 'Within port';
  return d.eea && a.eea ? 'EU–EU' : d.eea && !a.eea ? 'EU→non-EU' : !d.eea && a.eea ? 'non-EU→EU' : 'Out of scope';
}
const vfFld = (label, html) => `<div style="display:flex;flex-direction:column;gap:3px"><span class="l">${label}</span>${html}</div>`;

function openVoyageForm(imo, portMode) {
  const VF = {
    tab: 'voyage', unlocked: false, dep: { country: '', port: '' }, arr: { country: '', port: '' },
    atdDate: '', atdTime: '', ataDate: '', ataTime: '', notes: '',
    sea: { regular: '', ice: '', anchorage: '' }, dist: { regular: '', ice: '', laden: '' }, cargo: { mass: '' }, emissions: [],
  };
  const m = modal('Voyage emissions', '<div id="vfBody"></div>',
    '<button class="btn dark" id="vfSave">Save</button><button class="btn" id="vfReset">Reset</button><button class="btn" id="vfClose">Close</button>');
  const year = () => +((VF.atdDate || '').slice(0, 4)) || new Date().getFullYear();
  const totals = () => { const s = k => VF.emissions.reduce((a, e) => a + (+e[k] || 0), 0); return { mrv: s('mrv'), ets: s('ets'), dcs: s('dcs'), cons: s('amount') }; };

  function render() {
    if (!VF.unlocked && VF.dep.country && VF.arr.country && VF.atdDate) VF.unlocked = true;
    const t = totals();
    const tabs = VF.unlocked ? VF_TABS : VF_TABS.slice(0, 1);
    $('#vfBody').innerHTML = `
      <div class="l" style="margin-bottom:10px">Total Voyage CO₂eq Emissions — <b>MRV:</b> ${num(t.mrv)} t · <b>ETS:</b> ${num(t.ets)} t · <b>DCS:</b> ${num(t.dcs)} t</div>
      <div class="tabs mp-tabs">${tabs.map(([k, l]) => `<button data-vt="${k}"${k === VF.tab ? ' class="active"' : ''}>${esc(l)}</button>`).join('')}</div>
      <div id="vfTab" style="padding-top:12px;min-width:620px">${vfTabHtml(VF, t)}</div>`;
    bind();
  }
  function bind() {
    $('#vfBody').querySelectorAll('[data-vt]').forEach(b => b.onclick = () => { VF.tab = b.dataset.vt; render(); });
    const on = (id, fn, ev) => { const el = document.getElementById(id); if (el) el[ev || (el.tagName === 'SELECT' || el.type === 'date' || el.type === 'time' ? 'onchange' : 'oninput')] = () => fn(el.value); };
    const unlock = () => { if (!VF.unlocked && VF.dep.country && VF.arr.country && VF.atdDate) render(); };
    on('vfDepC', v => { VF.dep.country = v; unlock(); }); on('vfDepP', v => { VF.dep.port = v; });
    on('vfArrC', v => { VF.arr.country = v; unlock(); }); on('vfArrP', v => { VF.arr.port = v; });
    on('vfAtdD', v => { VF.atdDate = v; unlock(); }); on('vfAtdT', v => { VF.atdTime = v; });
    on('vfAtaD', v => { VF.ataDate = v; }); on('vfAtaT', v => { VF.ataTime = v; });
    on('vfNotes', v => { VF.notes = v; });
    on('vfSeaR', v => { VF.sea.regular = v; }); on('vfSeaI', v => { VF.sea.ice = v; }); on('vfSeaA', v => { VF.sea.anchorage = v; });
    on('vfDistR', v => { VF.dist.regular = v; }); on('vfDistI', v => { VF.dist.ice = v; }); on('vfDistL', v => { VF.dist.laden = v; });
    on('vfCargo', v => { VF.cargo.mass = v; const tw = document.getElementById('vfTw'); if (tw) tw.textContent = num((+v || 0) * (+VF.dist.regular || 0)); });
    const add = document.getElementById('vfAddEm'); if (add) add.onclick = () => openAddEmission(VF, year(), render);
    $('#vfTab').querySelectorAll('[data-em-del]').forEach(b => b.onclick = () => { VF.emissions.splice(+b.dataset.emDel, 1); render(); });
  }
  $('#vfClose').onclick = m.close;
  $('#vfReset').onclick = () => { openVoyageForm(imo, portMode); m.close(); };
  $('#vfSave').onclick = async () => {
    if (!VF.dep.country || !VF.arr.country) { toast('Kalkış ve varış ülkesi gerekli'); return; }
    if (!VF.atdDate || !VF.ataDate) { toast('ATD ve ATA tarihi gerekli'); return; }
    if (!VF.emissions.length) { toast('CO₂eq Emissions sekmesinden en az bir emisyon satırı ekleyin'); return; }
    const cat = portMode ? 'Within port' : vfCategory(VF);
    const fuels = VF.emissions.map(e => ({ fuelKey: e.fuelKey, mass: +e.amount || 0, machine: e.sourceClass || 'Not applicable', category: cat, redII: false }));
    const depName = VF.dep.port || (VF_COUNTRIES.find(x => x.c === VF.dep.country) || {}).n || VF.dep.country;
    const arrName = VF.arr.port || (VF_COUNTRIES.find(x => x.c === VF.arr.country) || {}).n || VF.arr.country;
    const btn = $('#vfSave'); btn.disabled = true;
    try {
      await api.recordVoyage(imo, {
        departurePort: depName, arrivalPort: arrName,
        departureDate: VF.atdDate, arrivalDate: VF.ataDate,
        departureTime: VF.atdTime || undefined, arrivalTime: VF.ataTime || undefined,
        distanceNm: ((+VF.dist.regular || 0) + (+VF.dist.ice || 0)) || undefined,
        seaHours: ((+VF.sea.regular || 0) + (+VF.sea.ice || 0) + (+VF.sea.anchorage || 0)) || undefined,
        etsYear: year(), iceClass: false, fuels,
      });
      m.close(); toast('Sefer kaydedildi'); renderShipTab(imo, portMode ? 'port' : 'voyage');
    } catch (e) { toast((e && e.message) || 'Kaydedilemedi'); btn.disabled = false; }
  };
  render();
}

function vfTabHtml(VF, t) {
  const cOpts = sel => `<option value="">Select country…</option>` + VF_COUNTRIES.map(x => `<option value="${x.c}"${x.c === sel ? ' selected' : ''}>${esc(x.n)}</option>`).join('');
  const nIn = (id, val) => `<input id="${id}" type="number" min="0" step="any" value="${esc(val)}" style="max-width:160px">`;
  const grid = inner => `<div style="display:grid;grid-template-columns:1fr 1fr;gap:12px 24px">${inner}</div>`;
  switch (VF.tab) {
    case 'voyage':
      return grid(
        vfFld('Port of departure *', `<select id="vfDepC">${cOpts(VF.dep.country)}</select><input id="vfDepP" value="${esc(VF.dep.port)}" placeholder="Port of departure" style="margin-top:4px">`) +
        vfFld('Port of arrival *', `<select id="vfArrC">${cOpts(VF.arr.country)}</select><input id="vfArrP" value="${esc(VF.arr.port)}" placeholder="Port of arrival" style="margin-top:4px">`) +
        vfFld('ATD *', `<span style="display:flex;gap:6px"><input id="vfAtdD" type="date" value="${esc(VF.atdDate)}"><input id="vfAtdT" type="time" value="${esc(VF.atdTime)}"></span>`) +
        vfFld('ATA *', `<span style="display:flex;gap:6px"><input id="vfAtaD" type="date" value="${esc(VF.ataDate)}"><input id="vfAtaT" type="time" value="${esc(VF.ataTime)}"></span>`) +
        `<div style="grid-column:1/-1">${vfFld('Additional notes', `<textarea id="vfNotes" rows="2" style="width:100%">${esc(VF.notes)}</textarea>`)}</div>`);
    case 'sea':
      return grid(vfFld('Regular navigation (hours)', nIn('vfSeaR', VF.sea.regular)) + vfFld('Through Ice (hours)', nIn('vfSeaI', VF.sea.ice)) + vfFld('At anchorage (hours)', nIn('vfSeaA', VF.sea.anchorage)));
    case 'dist':
      return grid(vfFld('Regular navigation (n mile)', nIn('vfDistR', VF.dist.regular)) + vfFld('Through Ice (n mile)', nIn('vfDistI', VF.dist.ice)) + vfFld('On laden voyage (n mile)', nIn('vfDistL', VF.dist.laden)));
    case 'cargo':
      return grid(vfFld('Cargo (mass) * (m tonnes)', nIn('vfCargo', VF.cargo.mass)) + vfFld('Transport work (m tonnes · n miles)', `<b id="vfTw">${num((+VF.cargo.mass || 0) * (+VF.dist.regular || 0))}</b>`));
    case 'co2': {
      const rows = VF.emissions.map((e, i) => `<tr>
        <td class="l"><button class="btn" data-em-del="${i}" title="Delete" style="padding:2px 8px">×</button></td>
        <td class="l">${esc(e.report)}</td><td class="l">${esc(EF_TABLE[e.fuelKey] ? EF_TABLE[e.fuelKey].label : e.fuelKey)}</td>
        <td class="l">${esc(e.sourceType)} (${esc(e.sourceClass)})</td><td>${num(e.amount)}</td>
        <td class="l">${esc(e.diff || '')}</td><td class="l">${esc(e.ef)}</td><td>${num(e.mrv)}</td></tr>`).join('');
      return `<div class="tablewrap"><table class="calc">
        <thead><tr><th></th><th class="l">Report</th><th class="l">Fuel Type</th><th class="l">Emissions source</th><th>Amount [t]</th><th class="l">Differentiating criteria</th><th class="l">Emission factors</th><th>CO₂eq [t]</th></tr></thead>
        <tbody>${rows || '<tr><td colspan="8" class="l">No records found!</td></tr>'}</tbody></table></div>
        <div style="margin-top:12px;display:flex;gap:18px;align-items:center;flex-wrap:wrap">
          <button class="btn dark" id="vfAddEm">Add emissions</button>
          <span class="l">Total consumption <b>${num(t.cons)}</b> m tonnes</span>
          <span class="l">Total CO₂eq — MRV: <b>${num(t.mrv)}</b> · ETS: <b>${num(t.ets)}</b> · DCS: <b>${num(t.dcs)}</b> t</span>
        </div>`;
    }
    case 'ccs': return '<div class="placeholder">CCS and CCU — not implemented yet.</div>';
    default: return '';
  }
}

// İçteki ikinci popup: bir sefere emisyon satırı ekle (canlı MRV/ETS/DCS hesabı). Save → VF.emissions'a ekler.
function openAddEmission(VF, year, onAdd) {
  const fuelOpts = Object.entries(EF_TABLE).map(([k, e]) => `<option value="${k}">${esc(e.label)}</option>`).join('');
  const machOpts = Object.keys(CALC_MACHINES).map(mc => `<option>${esc(mc)}</option>`).join('');
  const srcTypes = ['Main engine', 'Auxiliary engine', 'Boiler', 'Gas turbine', 'Inert gas generator', 'Other'];
  const body = `
    <div style="display:grid;grid-template-columns:1fr 1fr;gap:10px 24px">
      ${vfFld('Report', `<span><label class="l" style="margin-right:12px"><input type="radio" name="emRep" value="Fuel Consumption" checked> Fuel Consumption</label><label class="l"><input type="radio" name="emRep" value="Direct Emissions"> Direct Emissions</label></span>`)}
      ${vfFld('Fuel type *', `<select id="emFuel">${fuelOpts}</select>`)}
      ${vfFld('Emission Source Type', `<select id="emType">${srcTypes.map(x => `<option>${x}</option>`).join('')}</select>`)}
      ${vfFld('Emission Source Class', `<select id="emClass">${machOpts}</select>`)}
      ${vfFld('Emission Source Name', `<input id="emName" placeholder="ES1">`)}
      ${vfFld('Amount * (m tonnes)', `<input id="emAmt" type="number" min="0" step="any" value="100">`)}
      ${vfFld('LCV (MJ/g)', `<input id="emLcv" type="number" step="any" placeholder="(ops.)">`)}
      ${vfFld('Differentiating criteria', `<input id="emDiff">`)}
      ${vfFld('Emission Factors', `<b>Default</b>`)}
    </div>
    <div id="emCalc" style="margin-top:12px"></div>`;
  const m2 = modal('Add voyage emissions', body, '<button class="btn dark" id="emSave">Save</button><button class="btn" id="emClose">Close</button>');
  const read = () => ({ fuel: $('#emFuel').value, mass: +$('#emAmt').value || 0, mach: $('#emClass').value });
  function recompute() {
    const { fuel, mass, mach } = read();
    const em = calcEmissions(fuel, mass, mach);
    const ets = calcEts(em, { fuel, machine: mach, mass, category: vfCategory(VF), redII: false }, year, false);
    $('#emCalc').innerHTML = `<div class="tablewrap"><table class="calc">
      <thead><tr><th class="l">GHG</th><th>MRV [t]</th><th>ETS [t]</th><th>DCS [t]</th></tr></thead>
      <tbody>
        <tr><td class="l">CH₄</td><td>${num(em.ch4, 3)}</td><td>${num(em.ch4, 3)}</td><td>—</td></tr>
        <tr><td class="l">CO₂</td><td>${num(em.co2)}</td><td>${num(em.co2)}</td><td>${num(em.co2)}</td></tr>
        <tr><td class="l">N₂O</td><td>${num(em.n2o, 3)}</td><td>${num(em.n2o, 3)}</td><td>—</td></tr>
        <tr><td class="l"><b>Total CO₂eq (GWP100)</b></td><td><b>${num(em.co2e)}</b></td><td><b>${num(ets)}</b></td><td><b>${num(em.co2)}</b></td></tr>
      </tbody></table></div>`;
  }
  ['emFuel', 'emAmt', 'emClass'].forEach(id => { const el = document.getElementById(id); if (el) { el.oninput = recompute; el.onchange = recompute; } });
  recompute();
  $('#emClose').onclick = m2.close;
  $('#emSave').onclick = () => {
    const { fuel, mass, mach } = read();
    if (!(mass > 0)) { toast('Amount > 0 olmalı'); return; }
    const em = calcEmissions(fuel, mass, mach);
    const ets = calcEts(em, { fuel, machine: mach, mass, category: vfCategory(VF), redII: false }, year, false);
    const rep = (m2.el.querySelector('input[name="emRep"]:checked') || {}).value || 'Fuel Consumption';
    VF.emissions.push({ report: rep, fuelKey: fuel, sourceType: $('#emType').value, sourceClass: mach, sourceName: $('#emName').value, amount: mass, unit: 'm tonnes', lcv: $('#emLcv').value, diff: $('#emDiff').value, ef: 'Default', co2: em.co2, ch4: em.ch4, n2o: em.n2o, co2e: em.co2e, mrv: em.co2e, ets, dcs: em.co2 });
    m2.close(); onAdd();
  };
}

// Yıllık emisyon özeti — seferlerin rejim başına toplamı (THETIS "Annual emissions")
function annualEmissionsHtml(voyages) {
  const byPeriod = {};
  voyages.forEach(v => { (v.records || []).forEach(c => {
    const key = c.period || (v.departureDate || '').slice(0, 4);
    byPeriod[key] = byPeriod[key] || { Mrv: 0, Ets: 0, Dcs: 0, n: 0 };
    byPeriod[key][c.regime] = (byPeriod[key][c.regime] || 0) + c.total;
  }); });
  // sefer sayısı dönem başına
  voyages.forEach(v => { const key = (v.records && v.records[0] && v.records[0].period) || (v.departureDate || '').slice(0, 4); if (byPeriod[key]) byPeriod[key].n++; });
  const rows = Object.keys(byPeriod).sort().map(p => {
    const t = byPeriod[p];
    return `<tr><td>${esc(p)}</td><td>${t.n}</td><td>${num(t.Mrv)}</td><td>${num(t.Ets)}</td><td>${num(t.Dcs)}</td></tr>`;
  }).join('');
  return `<p class="wsec-sub" style="margin:10px 0 6px">Dönem başına toplulaştırılmış emisyon (sefer + liman kayıtlarından). Emisyon Raporu bu toplamı taşır.</p>
    <div class="tablewrap"><table class="calc">
      <thead><tr><th>Dönem</th><th>Sefer sayısı</th><th>MRV CO₂e [t]</th><th>ETS CO₂e [t]</th><th>DCS CO₂ [t]</th></tr></thead>
      <tbody>${rows || '<tr><td colspan="5" class="l">Kayıt yok.</td></tr>'}</tbody></table></div>`;
}

/* ===================== Company detail ===================== */
const TABS = [['company', 'Company'], ['verifier', 'Verifier'], ['authority', 'Administering Authority'], ['docs', 'Docs']];
const field = (k, v) => `<span class="k">${k}</span><span class="v" data-tip="${esc(v)}">${esc(v)}</span>`;
const fieldHtml = (k, html) => `<span class="k">${k}</span><span class="v">${html}</span>`;
const blank = n => '<span class="blank"></span>'.repeat(n);

function renderCompany(id, tab) {
  const c = Object.values(COMPANIES).find(x => String(x.id) === String(id));
  if (!c) { $('#view').innerHTML = messageBoardHtml('mycompanies') + '<div class="placeholder">Company not found.</div>'; bindMessageBoard('mycompanies'); return; }
  state.tab = TABS.some(([k]) => k === tab) ? tab : 'company';
  const reports = ROWS.filter(r => r.imo === c.imo && r.period).sort((a, b) => b.period - a.period);
  const latest = reports[0] || {};
  const verifier = VERIFIERS[latest.verifier] || null;

  $('#view').innerHTML = `
  ${messageBoardHtml('mycompanies')}
  <section class="detail">
    <div class="bar">
      <button class="btn" id="backBtn">MyCompanies</button>
      <button class="btn dark">Company</button>
      <button class="btn split" id="cerBtn"${reports.length ? '' : ' disabled'}>Company Emission Report<i></i></button>
      <span class="right">
        <button class="btn" id="printBtn">Print to PDF</button>
        <button class="btn" id="histBtn">Data history</button>
      </span>
    </div>

    <div class="summary">
      ${field('IMO Number', c.imo)}${field('Name', c.name)}${field('Verifier', latest.verifier)}
      ${field('CER status', latest.cer ? `${latest.cer} (${latest.period})` : '')}
      ${fieldHtml('Country', flag(c.country))}${fieldHtml('Attributed to MS', flag(c.ms))}${field('CVR status', latest.cvr)}
    </div>

    <div class="tabs">${TABS.map(([k, l]) => `<button data-tab="${k}"${state.tab === k ? ' class="active"' : ''}>${l}</button>`).join('')}</div>
    <div id="tabBody"></div>
  </section>`;

  bindMessageBoard('mycompanies');
  $('#view').querySelectorAll('[data-tab]').forEach(b => b.onclick = () => {
    location.hash = `#private/mycompanies/company/${c.id}/${b.dataset.tab}`;
  });
  $('#backBtn').onclick = () => { location.hash = '#private/mycompanies'; };
  $('#printBtn').onclick = () => window.print();
  $('#histBtn').onclick = () => toast('No data history for this company.');
  $('#cerBtn').onclick = e => {
    e.stopPropagation();
    popup(e.currentTarget, reports.map(r => `<div class="item" data-go="${r.period}">${r.period} – ${esc(r.cer)}</div>`).join(''),
      period => { const r = reports.find(x => String(x.period) === period); toast(`Company Emission Report ${r.period}: ${r.cer}`); });
  };

  const body = $('#tabBody');
  if (state.tab === 'company') body.innerHTML = companyTab(c);
  if (state.tab === 'verifier') { body.innerHTML = verifierTab(verifier); bindVerifier(c, verifier); }
  if (state.tab === 'authority') body.innerHTML = authorityTab(c.authority);
  if (state.tab === 'docs') { body.innerHTML = docsTab(c); bindDocs(c); }
}

function companyTab(c) {
  const p = c.contact;
  return `
    <div class="notice">Changes in Company details can only be done under Config menu by a Company user having the Config Administrator role</div>
    <div class="fields">
      ${field('IMO Number', c.imo)}${field('Name', c.name)}${field('Principal place of business', c.ppb)}
      ${field('Address', c.address)}${field('City', c.city)}${fieldHtml('Country', flag(c.country))}
    </div>
    <div class="section-title">Contact Person</div>
    <div class="fields">
      ${field('Name', p.name)}${field('Title', p.title)}${field('Job Title', p.jobTitle)}
      ${field('Address', p.address)}${field('Email', p.email)}${field('Telephone', p.phone)}
    </div>`;
}

function verifierTab(v) {
  if (!v) return '<div class="placeholder">No verifier assigned.</div>';
  const ct = v.contact;
  const contact = state.editingVerifier ? `
    <div class="fields">
      <span class="k">Name</span><span><input id="vc-name" value="${esc(ct.name)}"></span>
      <span class="k">Email</span><span><input id="vc-email" type="email" value="${esc(ct.email)}"></span>
      ${blank(2)}
    </div>
    <div class="formbtns"><button class="btn wide" id="vcSave">Save</button><button class="btn wide" id="vcCancel">Cancel</button></div>` : `
    <div class="fields">${field('Name', ct.name)}${field('Email', ct.email)}${blank(2)}</div>
    <div class="formbtns"><button class="btn wide" id="vcEdit">Edit</button></div>`;
  return `
    <div class="fields">
      ${field('Number', v.number)}${field('Name', v.name)}${field('Principal place of business', v.ppb)}
      ${field('Address', v.address)}${field('City', v.city)}${fieldHtml('Country', flag(v.country))}
      ${field('Registered By', v.registeredBy)}${field('NAB', v.nab)}${field('Accreditation Number', v.accreditation)}
    </div>
    <div class="section-title">Contact Person</div>
    ${contact}`;
}
function bindVerifier(c, v) {
  if (!v) return;
  const rerender = () => renderCompany(c.id, 'verifier');
  $('#vcEdit')?.addEventListener('click', () => { state.editingVerifier = true; rerender(); });
  $('#vcCancel')?.addEventListener('click', () => { state.editingVerifier = false; rerender(); });
  $('#vcSave')?.addEventListener('click', () => {
    v.contact.name = $('#vc-name').value.trim();
    v.contact.email = $('#vc-email').value.trim();
    state.editingVerifier = false; rerender(); toast('Verifier contact saved.');
  });
}

function authorityTab(a) {
  return `
    <div class="fields aa">
      ${fieldHtml('Member State', flag(a.ms))}${blank(4)}
      ${field('Attribution date', a.date)}${field('Attribution year', a.year)}${field('Attribution criteria', a.criteria)}
    </div>
    <div class="section-title">Contact Person</div>
    <table class="plain rtable">
      <thead><tr><th>Name</th><th>Email</th><th>Telephone</th><th>Website</th><th>Address</th></tr></thead>
      <tbody>${a.contacts.map(p => `<tr>
        <td data-label="Name">${esc(p.name)}</td><td data-label="Email">${esc(p.email)}</td><td data-label="Telephone">${esc(p.phone)}</td>
        <td data-label="Website">${esc(p.website)}</td><td data-label="Address">${esc(p.address)}</td></tr>`).join('')
        || '<tr class="empty"><td colspan="5" class="none">No records found!</td></tr>'}</tbody>
    </table>`;
}

// Widths (%) measured from the reference screenshot.
const DOC_COLS = [['', 7.77], ['Upload Date', 8.03], ['User', 12.15], ['Entity', 5.92],
                  ['Type', 23.14], ['Reporting Period', 18.28], ['File', 12.26], ['Description', 12.45]];

function docsTab(c) {
  const docs = DOCS[c.id] || [];
  const n = docs.length ? 1 : 0;
  const cell = (i, html, extra = '') => `<td data-label="${DOC_COLS[i][0]}"${extra}>${html}</td>`;
  return `
    <table class="docs rtable">
      <colgroup>${DOC_COLS.map(([, w]) => `<col style="width:${w}%">`).join('')}</colgroup>
      <thead><tr><th><input type="checkbox" id="docAll"></th><th>Upload Date&nbsp;<span class="arrow">↑</span></th>${
        DOC_COLS.slice(2).map(([l]) => `<th>${l}</th>`).join('')}</tr></thead>
      <tbody>${docs.map((d, i) => `<tr class="doc">
        <td class="wide"><input type="checkbox" class="docChk" data-i="${i}"></td>
        ${cell(1, esc(d.date))}${cell(2, esc(d.user))}${cell(3, esc(d.entity))}${cell(4, esc(d.type))}${cell(5, esc(d.period))}
        ${cell(6, `<a href="#" data-dl="${i}">${esc(d.file)}</a>`)}${cell(7, esc(d.description), ` data-tip="${esc(d.description)}"`)}</tr>`).join('')
        || `<tr class="empty"><td colspan="${DOC_COLS.length}" class="none">No records found!</td></tr>`}</tbody>
    </table>
    <div class="pager">
      ${pagerHtml(n, n, true)}
      <span class="right">${docs.length ? `Displaying 1 - ${docs.length} of ${docs.length}` : 'No data to display'}</span>
    </div>
    <div class="docbtns">
      <button class="btn" id="docAdd">Add document</button>
      <button class="btn" id="docDlSel" disabled>Download selected</button>
      <button class="btn" id="docDlAll">Download All</button>
      <input type="file" id="docFile" class="hidden" multiple>
    </div>`;
}
function bindDocs(c) {
  const docs = DOCS[c.id] ||= [];
  const chks = () => [...document.querySelectorAll('.docChk')];
  const syncSel = () => { $('#docDlSel').disabled = !chks().some(x => x.checked); };
  $('#docAdd').onclick = () => $('#docFile').click();
  $('#docFile').onchange = e => {
    const latest = ROWS.filter(r => r.imo === c.imo && r.period).sort((a, b) => b.period - a.period)[0];
    for (const f of e.target.files) {
      const description = prompt(`Description for "${f.name}"`, '') ?? '';
      docs.push({ date: new Date().toLocaleString('en-GB'), user: 'Config Administrator', entity: 'Company',
                  type: 'Other', period: latest?.period ?? '', file: f.name, description, blob: f });
    }
    renderCompany(c.id, 'docs');
  };
  $('#docAll').onchange = e => { chks().forEach(x => x.checked = e.target.checked); syncSel(); };
  chks().forEach(x => x.onchange = syncSel);
  document.querySelectorAll('[data-dl]').forEach(a => a.onclick = e => { e.preventDefault(); const d = docs[+a.dataset.dl]; download(d.file, d.blob); });
  $('#docDlSel').onclick = () => chks().filter(x => x.checked).forEach(x => { const d = docs[+x.dataset.i]; download(d.file, d.blob); });
  $('#docDlAll').onclick = () => docs.length ? docs.forEach(d => download(d.file, d.blob)) : toast('No documents to download.');
  $('#tabBody [data-pg="refresh"]').onclick = () => renderCompany(c.id, 'docs');
}

/* ===================== Monitoring plan ===================== */
const MP_TABS = [
  ['mp-particulars', 'MP<br>particulars'], ['ship', 'Ship'], ['company', 'Company'], ['measuring-equipment', 'Measuring<br>equipment'],
  ['emission-sources', 'Emission<br>sources'], ['fuel-tanks', 'Fuel<br>tanks'], ['fuel-types', 'Fuel types<br>and EF'], ['fuel-consumption', 'Fuel<br>consump.'],
  ['ccs-ccu', 'CCS and CCU'], ['navigation', 'Navigation'], ['cargo', 'Cargo'], ['control-activities', 'Control<br>activities'],
  ['further-info', 'Further<br>info.'], ['non-conformities', 'Non<br>conformities'], ['mp-revision', 'MP<br>revision'], ['docs', 'Docs'],
];
const MP_ACTIONS = ['Submit to Verifier', 'Submit to Admin Authority', 'Revise plan', 'Revalidate', 'Print to PDF', 'Data history', 'Clone', 'Delete'];
const flagOpt = { html: flag };
// Field layouts: one array per row, [label, key, options] per label/value pair, null for an empty slot.
const MP_FIELDS = {
  particulars: [[['Creation date', 'created'], ['MRV Monitoring plan status', 'status', { readonly: true }]],
                [['Date of first submission to Verifier', 'firstToVerifier'], ['Date of first submission to AA', 'firstToAA']],
                [['Date of first approval by AA', 'firstApprovalAA'], null]],
  ship: [[['IMO', 'imo', { readonly: true }], ['Name', 'name'], ['Flag', 'flag', flagOpt]],
         [['Ship Type', 'type'], ['Gross Tonnage', 'gt'], ['Port of registry', 'registry']],
         [['PSC Ship Type', 'psc'], ['Deadweight', 'dwt'], ['Home port', 'home']],
         [['Ice Class', 'ice'], ['Classification Society', 'classSoc'], ['Technical efficiency', 'eff']],
         [['Other characteristics', 'other'], null, null]],
  owner: [[['Number', 'number'], ['Name', 'name'], ['Tax number', 'tax']],
          [['Contact person', 'contact'], ['Email', 'email'], ['Telephone', 'phone']],
          [['Address', 'address'], ['City', 'city'], ['Country', 'country', flagOpt]],
          [['Principal place of business', 'ppb'], null, null]],
  company: [[['Nature', 'nature'], null, null],
            [['Number', 'number'], ['Name', 'name'], ['Principal place of business', 'ppb']],
            [['Address', 'address'], ['City', 'city'], ['Country', 'country', flagOpt]],
            [['Country of registration', 'registration'], null, null]],
  contact: [[['Name', 'name'], ['Title', 'title'], ['Job Title', 'jobTitle']],
            [['Address', 'address'], ['Email', 'email'], ['Telephone', 'phone']]],
};
// Grid columns; w = width in % (the Actions column is a fixed width).
const EQUIPMENT_COLS = [
  { key: 'name', label: 'Measuring equipment', w: 30 }, { key: 'appliedTo', label: 'Applied to', w: 30 },
  { key: 'description', label: 'Technical description', w: 33.5, left: true }];
const SOURCE_COLS = [
  { key: 'no', label: 'Number', sorted: true, w: 5.3 }, { key: 'ident', label: 'Identification', w: 11.8 },
  { key: 'cls', label: 'Emission Source Class', w: 12 },
  { key: 'fuels', label: 'Slip Defined by user<br>Potential fuel types to be used | Legal Framework', text: 'Potential fuel types to be used', w: 22.6 },
  { key: 'method', label: 'Monitoring method', w: 12.1 }, { key: 'equip', label: 'Measuring<br>equipment description', w: 11.8 },
  { key: 'unc', label: 'Level of<br>uncertainty +/-<br>[%]', w: 8.3 }, { key: 'other', label: 'Other technical<br>description', w: 9.5 }];
const TANK_COLS = [
  { key: 'no', label: 'Number', sorted: true, w: 8.8 }, { key: 'ident', label: 'Identification', w: 15.7 },
  { key: 'fuels', label: 'Potential fuel<br>types to be used', w: 15.3 }, { key: 'method', label: 'Monitoring method', w: 17.2 },
  { key: 'equip', label: 'Measuring<br>equipment description', w: 15.5 }, { key: 'unc', label: 'Level of<br>uncertainty +/- [%]', w: 11.2 },
  { key: 'density', label: 'Method for determination<br>of<br>density of fuel in tank', w: 9.9 }];
const FUEL_TYPE_COLS = [
  { key: 'origin', label: 'Fuel origin', w: 14 }, { key: 'type', label: 'Fuel type', w: 18.5 },
  { key: 'ef', label: 'EFs defined by user<br><span class="info">ⓘ</span> [TTW - Slip] Method for determining EFs', text: 'EFs / Method for determining EFs', w: 33.7, left: true },
  { key: 'density', label: 'Method for determination<br>of density', w: 16.5 }, { key: 'desc', label: 'Fuel description', w: 13.6 }];
const CCS_COLS = [
  { key: 'no', label: 'Number', sorted: true, w: 7 }, { key: 'ident', label: 'Identification', w: 18.5 },
  { key: 'type', label: 'Type<br>(CCS / CCU)', w: 14.5 }, { key: 'method', label: 'Monitoring method', w: 19.5 },
  { key: 'equip', label: 'Measuring<br>equipment description', w: 17 }, { key: 'unc', label: 'Level of<br>uncertainty +/- [%]', w: 11 }];

// Multi-line cell: each line is cut separately with an ellipsis.
const lines = v => v === '' || v == null ? '' : String(v).split('\n').map(l => `<div class="ln" data-tip="${esc(l)}">${esc(l)}</div>`).join('');

function infoGrid(spec, obj, name, editing, cls = '') {
  return `<div class="fields${cls ? ' ' + cls : ''}">${spec.flat().map(p => {
    if (!p) return blank(2);
    const [label, key, opt = {}] = p;
    if (editing && !opt.readonly) return `<span class="k">${label}</span><span><input data-o="${name}" data-k="${key}" value="${esc(obj[key])}"></span>`;
    return opt.html ? fieldHtml(label, opt.html(obj[key])) : field(label, obj[key]);
  }).join('')}</div>`;
}

function mpGrid(cols, rows, kind) {
  return `
    <table class="grid rtable cols lines">
      <colgroup><col class="c-act">${cols.map(c => `<col style="width:${c.w}%">`).join('')}</colgroup>
      <thead><tr><th class="nosort"></th>${cols.map(c => `<th class="nosort">${c.label}${c.sorted ? '&nbsp;<span class="arrow">↑</span>' : ''}</th>`).join('')}</tr></thead>
      <tbody>${rows.map((r, i) => `
        <tr><td class="act"><button class="actbtn split" data-grid="${kind}" data-i="${i}">Actions<i></i></button></td>
        ${cols.map(c => `<td${c.left ? ' class="left"' : ''} data-label="${esc(c.text || c.label.replace(/<br>/g, ' '))}">${lines(r[c.key])}</td>`).join('')}</tr>`).join('')
        || `<tr class="empty"><td colspan="${cols.length + 1}" class="none">No records found!</td></tr>`}</tbody>
    </table>`;
}

function procedureHtml(values, i) {
  const editing = state.mpEdit === `proc-${i}`;
  return `
    <div class="section-title small">${PROCEDURE_TITLES[i]}</div>
    <table class="kv">${PROCEDURE_ROWS.map((label, j) => `<tr><td class="kv-k">${esc(label)}</td><td>${editing
      ? `<textarea data-proc="${i}" data-j="${j}" rows="${j === 3 ? 6 : 1}">${esc(values[j])}</textarea>`
      : esc(values[j]).replace(/\n/g, '<br>')}</td></tr>`).join('')}</table>
    <div class="formbtns">${editing
      ? `<button class="btn wide" data-proc-save="${i}">Save</button><button class="btn wide" data-mp-cancel>Cancel</button>`
      : `<button class="btn wide" data-proc-edit="${i}">Edit</button>`}</div>`;
}

// Generic single procedure stored on the plan under `key` (an array in PROCEDURE_ROWS order).
function procBlock(title, values, key) {
  const editing = state.mpEdit === key;
  return `
    <div class="section-title small">${title}</div>
    <table class="kv">${PROCEDURE_ROWS.map((label, j) => `<tr><td class="kv-k">${esc(label)}</td><td>${editing
      ? `<textarea data-gproc="${key}" data-j="${j}" rows="${j === 3 ? 6 : 1}">${esc(values[j])}</textarea>`
      : esc(values[j]).replace(/\n/g, '<br>')}</td></tr>`).join('')}</table>
    <div class="formbtns">${editing
      ? `<button class="btn wide" data-gproc-save="${key}">Save</button><button class="btn wide" data-mp-cancel>Cancel</button>`
      : `<button class="btn wide" data-gproc-edit="${key}">Edit</button>`}</div>`;
}

function mpTabHtml(tab, mp) {
  const editing = state.mpEdit === tab;
  const buttons = (extra = '') => `<div class="formbtns">${editing
    ? '<button class="btn wide" id="mpSave">Save</button><button class="btn wide" data-mp-cancel>Cancel</button>'
    : `<button class="btn wide" id="mpEdit">Edit</button>${extra}`}</div>`;
  const fromShip = '<button class="btn" id="mpUpdate">Update from ship data</button>';
  switch (tab) {
    case 'mp-particulars':
      return infoGrid(MP_FIELDS.particulars, mp.particulars, 'particulars', editing, 'two') + buttons();
    case 'ship':
      return infoGrid(MP_FIELDS.ship, mp.ship, 'ship', editing) + '<div class="section-title">Owner</div>' +
        infoGrid(MP_FIELDS.owner, mp.owner, 'owner', editing) + buttons(fromShip);
    case 'company':
      return infoGrid(MP_FIELDS.company, mp.company, 'company', editing) + '<div class="section-title">Contact Person</div>' +
        infoGrid(MP_FIELDS.contact, mp.contact, 'contact', editing) + buttons(fromShip);
    case 'measuring-equipment':
      return mpGrid(EQUIPMENT_COLS, mp.equipment, 'equipment') +
        '<div class="formbtns"><button class="btn" id="mpAddEquipment">Add measurement equipment</button></div>' +
        mp.procedures.map(procedureHtml).join('');
    case 'emission-sources': return mpGrid(SOURCE_COLS, mp.sources, 'sources');
    case 'fuel-tanks': return mpGrid(TANK_COLS, mp.tanks, 'tanks');
    case 'fuel-types':
      return mpGrid(FUEL_TYPE_COLS, mp.fuelTypes, 'fuelTypes') +
        '<div class="formbtns"><button class="btn" id="mpAddFuel">Add fuel type</button></div>' +
        procBlock('Procedures, systems and responsibilities used to determine and update emission factors in accordance with Annex I to the EU MRV Regulation', mp.efProcedure, 'efProcedure');
    case 'fuel-consumption': {
      const sub = state.mpSub || 'consumption';
      const subTabs = [['consumption', 'Fuel consumption'], ['differentiated', 'Differentiated criteria'], ['gaps', 'Data Gaps']];
      const subNav = `<div class="subtabs">${subTabs.map(([k, l]) => `<button data-sub="${k}"${k === sub ? ' class="active"' : ''}>${l}</button>`).join('')}</div>`;
      let body;
      if (sub === 'differentiated')
        body = procBlock('Method used to determine fuel consumption for each differentiated reporting criterion', mp.fcDiff, 'fcDiff');
      else if (sub === 'gaps')
        body = procBlock('Method to be used to estimate fuel consumption in case of data gaps', mp.fcGaps, 'fcGaps') +
          '<p class="mp-note">Missing or invalid values are first corrected with secondary data, then with a back-up method defined in the plan, and only as a last resort estimated conservatively so that emissions are never under-stated. Every data gap is documented and reported to the Verifier.</p>';
      else
        body = procBlock('Procedures for determining fuel bunkered and fuel in tanks', mp.fcProcedure, 'fcProcedure') +
          '<p class="mp-note">Cross-checks between bunkering quantity as provided by the BDN and bunkering quantity measured on board are performed for each bunkering operation; differences exceeding the tolerance defined in the procedure are documented and reported to the Verifier.</p>';
      return subNav + body;
    }
    case 'ccs-ccu':
      return '<p class="mp-note">On-board CO₂ capture (CCS), utilisation (CCU) units and the fate of the captured CO₂ are declared here, in accordance with the EU MRV Regulation. This ship has no on-board carbon capture or utilisation equipment installed.</p>' +
        mpGrid(CCS_COLS, mp.ccs, 'ccs') +
        '<div class="formbtns"><button class="btn" id="mpAddCcs">Add CCS/CCU unit</button></div>';
    default: return '<div class="placeholder">This tab is not implemented yet.</div>';
  }
}

function renderMonitoringPlan(shipId, mpId, tab) {
  const s = SHIPS.find(x => String(x.id) === String(shipId) && String(x.mpId) === String(mpId));
  if (!s) { $('#view').innerHTML = messageBoardHtml('mp') + '<div class="placeholder">Monitoring plan not found.</div>'; bindMessageBoard('mp'); return; }
  const mp = monitoringPlan(s);
  tab = MP_TABS.some(([k]) => k === tab) ? tab : 'mp-particulars';
  const rerender = () => renderMonitoringPlan(s.id, s.mpId, tab);

  $('#view').innerHTML = `
  ${messageBoardHtml('mp')}
  <section class="detail">
    <div class="bar">
      <button class="btn" id="toFleet">MyFleet</button>
      <button class="btn" id="toShip">Ship</button>
      <button class="btn dark split" id="mpMenu">Monitoring Plan<i></i></button>
      <button class="btn split" id="reportsMenu">Reports<i></i></button>
      <span class="right">${MP_ACTIONS.map(a => `<button class="btn" data-mp-action="${a}">${a}</button>`).join('')}</span>
    </div>
    <div class="summary mp">
      ${field('IMO', s.imo)}${field('Name', mp.ship.name)}${field('Company', (COMPANIES[s.company] || {}).name || s.companyName || '')}${field('MRV MP status', mp.status)}
      ${field('Ship type', mp.ship.type)}${fieldHtml('Flag', flag(mp.ship.flag))}${field('Verifier', s.verifier)}
    </div>
    <div class="tabs mp-tabs">${MP_TABS.map(([k, l]) => `<button data-tab="${k}"${k === tab ? ' class="active"' : ''}>${l}</button>`).join('')}</div>
    <div id="tabBody">${mpTabHtml(tab, mp)}</div>
  </section>`;

  bindMessageBoard('mp');
  const view = $('#view');
  $('#toFleet').onclick = () => { location.hash = '#private/myfleet'; };
  $('#toShip').onclick = () => toast('The ship page is not implemented yet.');
  $('#mpMenu').onclick = e => {
    e.stopPropagation();
    popup(e.currentTarget, '<div class="item" data-go="mrv">MRV Monitoring Plan</div><div class="item" data-go="feu">FEU Monitoring Plan</div>', (go, it) => toast(it.textContent));
  };
  $('#reportsMenu').onclick = e => {
    e.stopPropagation();
    popup(e.currentTarget, `<div class="item" data-go="er">MRV Emission Report ${s.period}</div>`, (go, it) => toast(it.textContent));
  };
  view.querySelectorAll('[data-mp-action]').forEach(b => b.onclick = () => {
    const action = b.dataset.mpAction;
    if (action === 'Print to PDF') return window.print();
    if (action === 'Delete' && !confirm(`Delete the monitoring plan of ${mp.ship.name}?`)) return;
    toast(`${action} — ${mp.ship.name}`);
  });
  view.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => {
    location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/${b.dataset.tab}`;
  });

  // Edit / Save / Cancel for the field tabs and the procedure tables.
  $('#mpEdit')?.addEventListener('click', () => { state.mpEdit = tab; rerender(); });
  view.querySelectorAll('[data-proc-edit]').forEach(b => b.onclick = () => { state.mpEdit = `proc-${b.dataset.procEdit}`; rerender(); });
  view.querySelectorAll('[data-mp-cancel]').forEach(b => b.onclick = () => { state.mpEdit = null; rerender(); });
  $('#mpSave')?.addEventListener('click', () => {
    view.querySelectorAll('#tabBody input[data-o]').forEach(i => { mp[i.dataset.o][i.dataset.k] = i.value.trim(); });
    state.mpEdit = null; rerender(); toast('Saved.');
  });
  view.querySelectorAll('[data-proc-save]').forEach(b => b.onclick = () => {
    view.querySelectorAll(`textarea[data-proc="${b.dataset.procSave}"]`).forEach(t => { mp.procedures[t.dataset.proc][t.dataset.j] = t.value.trim(); });
    state.mpEdit = null; rerender(); toast('Saved.');
  });
  // Generic single-procedure tables (fuel types / fuel consumption / data gaps).
  view.querySelectorAll('[data-gproc-edit]').forEach(b => b.onclick = () => { state.mpEdit = b.dataset.gprocEdit; rerender(); });
  view.querySelectorAll('[data-gproc-save]').forEach(b => b.onclick = () => {
    const key = b.dataset.gprocSave;
    view.querySelectorAll(`textarea[data-gproc="${key}"]`).forEach(t => { mp[key][t.dataset.j] = t.value.trim(); });
    state.mpEdit = null; rerender(); toast('Saved.');
  });
  // Fuel-consumption sub-tabs.
  view.querySelectorAll('[data-sub]').forEach(b => b.onclick = () => { state.mpSub = b.dataset.sub; state.mpEdit = null; rerender(); });
  $('#mpUpdate')?.addEventListener('click', () => toast('Updated from ship data.'));
  $('#mpAddEquipment')?.addEventListener('click', () => toast('Add measurement equipment'));
  $('#mpAddFuel')?.addEventListener('click', () => toast('Add fuel type'));
  $('#mpAddCcs')?.addEventListener('click', () => toast('Add CCS/CCU unit'));
  view.querySelectorAll('[data-grid]').forEach(b => b.onclick = e => {
    e.stopPropagation();
    const row = mp[b.dataset.grid][+b.dataset.i];
    const name = String(row.name || row.ident || row.type).split('\n')[0];
    popup(b, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>', go => {
      if (go === 'delete' && !confirm(`Delete "${name}"?`)) return;
      toast(`${go === 'edit' ? 'Edit' : 'Delete'} — ${name}`);
    });
  });
}

/* ===================== Public (pre-login) pages ===================== */
const PUBLIC_TABS = [['eumrv', 'EU MRV'], ['emission-report', 'GHG Emission Report'], ['register', 'Register'], ['faq', 'FAQ']];
// The real Login button hands off to EU Login (the European Commission's sign-in);
// here it just enters the demo, so no credentials are asked for or collected.
const enterApp = () => { location.hash = '#private/mycompanies'; };

function publicLanding() {
  const link = (text, info) => `<a data-info="${esc(info)}">${esc(text)}</a>`;
  return `
  <section class="public-page landing">
    <p>Welcome to the EU-MRV system to report GHG emissions from ships according to the
      ${link('EU MRV Regulation', 'Regulation (EU) 2015/757')}, the
      ${link('EU ETS Directive for the Maritime sector', 'Directive 2003/87/EC')}, and the
      ${link('FuelEU Maritime Regulation', 'Regulation (EU) 2023/1805')}.</p>
    <p>To access the system, you should be either:</p>
    <ul>
      <li><b>Company</b> - a shipowner or any other organisation or persons which has assumed the responsibility for the operation of ships calling or departure from ports in the European Economic Area (EEA).</li>
      <li><b>Verifier</b> - a legal entity accredited by a national accreditation body under Regulation 765/2008, carrying out verification activities to assess the conformity of the documents transmitted by the Company.</li>
      <li><b>State</b> - state under whose laws the vessel is registered of licensed (Flag) or a MS Member State authority competent for EU MRV, ETS and Fuel EU legal frameworks.</li>
    </ul>
    <p>If you need support please check the ${link('FAQs', 'See the FAQ tab.')} or contact the System Support team at
      ${link('maritimesupportservices@emsa.europa.eu', 'maritimesupportservices@emsa.europa.eu')}</p>
    <div class="login-boxes">
      <div class="login-box">
        <h3>I am a registered user</h3>
        <button class="btn" id="loginBtn">Login</button>
        <a class="plink" data-info="The real system sends you to EU Login to reset your password.">I have forgotten my password</a>
        <a class="plink" data-info="The real system sends you to EU Login to recover your username.">I have forgotten my username</a>
      </div>
      <div class="login-box">
        <h3>Not a registered user</h3>
        <button class="btn" id="registerBtn">Register Now</button>
      </div>
    </div>
  </section>`;
}
// Links to external resources show a toast instead of navigating.
const bindPublicLinks = () => document.querySelectorAll('.public-page [data-info]')
  .forEach(a => a.onclick = e => { e.preventDefault(); toast(a.dataset.info); });

function registerPage() {
  const S = [
    ['1. ACCESS TO THETIS-MRV SYSTEM',
     ['THETIS-MRV System is free for all eligible users. Access to the system may be suspended, or terminated at any time for any reason including, but not limited to actions that may lead to liability for EMSA. The Agency may revise the TOS at any time. The eligible users must accept these TOS each time they use the Service and it is their responsibility to review it for any changes.']],
    ['2. ACCEPTABLE USE OF THE SYSTEM',
     ['Any use of the THETIS-MRV System and any activities conducted online through the THETIS-MRV System shall not violate any applicable law or regulation. EMSA cannot accept any responsibility for any injury or loss that results from inaccurate, unsuitable, offensive, or illegal use of the THETIS-MRV System.']],
    ['3. DISCLAIMER',
     ["All legitimate users of the THETIS-MRV System shall acknowledge that the service may not be uninterrupted or error-free. However any 'downtime' of the THETIS-MRV System shall not exempt users from reporting the required ship emissions. Furthermore, if the THETIS-MRV System is used to aggregate automatically annual emissions, the users shall be responsible to check and amend if necessary any possible erroneous calculations."]],
    ['4. PERSONAL DATA PROTECTION',
     ['Any processing of personal data by EMSA for the purposes of THETIS-MRV System shall be regulated pursuant to the provisions of Regulation (EU) 2018/1725 of the European Parliament and of the Council of 23 October 2018 on the protection of natural persons with regard to the processing of personal data by the Union institutions, bodies, offices and agencies and on the free movement of such data, and repealing Regulation (EC) No 45/2001 and Decision No 1247/2002/EC.',
      'The data processed will not be re-used for an incompatible purpose. EMSA will only disclose information if that is necessary for the fulfilment of the purpose(s) identified and to explicitly mentioned (categories of) recipients.',
      'In any case, the data subjects have the right to object to the processing of their personal data on legitimate compelling grounds except when it is processed in order to comply with a legal obligation, or is to be used for a purpose for which they have given their unambiguous consent.',
      'EMSA shall only keep the data for the time necessary to fulfil the purpose of processing.',
      'The Data Subjects have the right of access to their personal data and the right to rectify any such data that is inaccurate or incomplete. Should the Data Subjects have any queries concerning the processing of their personal data, they shall address them to the data controller (Head of Unit 1.3). Any data subject may also consult EMSA Data Protection Officer at: DPO@emsa.europa.eu.',
      'The Data Subjects shall have right of recourse at any time to the European Data Protection Supervisor.']],
  ];
  return `
    <section class="public-page">
      <h2 class="pub-title">Registration Disclaimer</h2>
      <p>Before you register as a THETIS-MRV user, please read the summary of its general terms and conditions of use set forth below. If you agree to these terms and conditions, please click "I Agree" to begin the registration process.</p>
      <div class="disclaimer">${S.map(([h, ps]) => `<h4>${esc(h)}</h4>${ps.map(p => `<p>${esc(p)}</p>`).join('')}`).join('')}</div>
      <div class="pub-center"><button class="btn" id="agreeBtn">I Agree</button></div>
    </section>`;
}

function faqPage() {
  return `
    <section class="public-page">
      <h2 class="pub-title">FAQ</h2>
      <div class="faq">${FAQ.map((f, i) => `
        <div class="faq-item${i === state.faqOpen ? ' open' : ''}">
          <div class="faq-q" data-i="${i}"><span>${esc(f.q)}</span><span class="faq-sign"></span></div>
          <div class="faq-a">${f.a}</div>
        </div>`).join('')}</div>
    </section>`;
}

function renderPublic(page) {
  document.querySelectorAll('#pubHeader nav.main a').forEach(a => a.classList.toggle('active', a.dataset.pub === page));
  if (page === 'eumrv') {
    $('#view').innerHTML = publicLanding();
    $('#loginBtn').onclick = e => { e.stopPropagation(); openRoleChooser(e.currentTarget); };
    $('#registerBtn').onclick = () => { location.hash = '#public/register'; };
    bindPublicLinks();
  } else if (page === 'emission-report') {
    renderListPage('emissionReport');
  } else if (page === 'register') {
    $('#view').innerHTML = registerPage();
    $('#agreeBtn').onclick = () => toast('Registration is not part of this demo.');
    bindPublicLinks();
  } else if (page === 'faq') {
    $('#view').innerHTML = faqPage();
    document.querySelectorAll('.faq-q').forEach(q => q.onclick = () => {
      const i = +q.dataset.i;
      state.faqOpen = state.faqOpen === i ? -1 : i;
      renderPublic('faq');
    });
    bindPublicLinks();
  } else {
    const title = (PUBLIC_TABS.find(([k]) => k === page)?.[1] || page).toUpperCase();
    $('#view').innerHTML = `<div class="placeholder">${esc(title)} — this section is not implemented yet.</div>`;
  }
}

/* ===================== Verifier dashboard (Insights / Emissions) ===================== */
const VERIFIER_TABS = [['cii', 'IMO Carbon Intensity Indicator'], ['eu-mrv-ets', 'EU MRV & ETS'], ['fueleu', 'FuelEU Maritime'], ['aer', 'Annual Efficiency Ratio']];
const num = (n, d = 2) => n == null || n === '' ? '' : Number(n).toLocaleString('en-US', { minimumFractionDigits: d, maximumFractionDigits: d });
const int = n => n == null || n === '' ? '' : Number(n).toLocaleString('en-US');
const DASH_NOTE = 'Data issues, warnings or lack of recent data can reduce the accuracy of the calculated results in Emissions Insights. For the GHG compliance vessels under your responsibility, data quality details are available here. Note: The indicator above does not consider additional vessels with GHG data.';

function statusBar() {
  const seg = (f, c) => `<span style="flex:${f};background:${c}"></span>`;
  const leg = (c, t) => `<span><i style="background:${c}"></i>${t}</span>`;
  return `
    <div class="status-q">Is my data in a good state and recently updated?</div>
    <div class="statusbar">${seg(DATA_STATUS.passed, '#5aa64b')}${seg(DATA_STATUS.warnings, '#e8a33d')}${seg(DATA_STATUS.issues, '#d64b3f')}</div>
    <div class="status-legend">
      ${leg('#5aa64b', 'Vessels with checks passed')}${leg('#e8a33d', 'Vessels with data warnings')}${leg('#d64b3f', 'Vessels with data issues')}
      ${leg('#b9c4cc', 'More than 30 days')}${leg('#cfe8f5', 'Submitted last 2 days')}
    </div>`;
}
function introBlock(paras, links) {
  return `
    <div class="dash-intro">
      <div class="text">${paras.map(p => `<p>${p}</p>`).join('')}
        ${['Calculation', 'Phase-in', 'Exemptions'].map(t => `<div class="collapse"><button data-collapse>${t}</button><div class="cbody">Details are not shown in this prototype.</div></div>`).join('')}
      </div>
      <div class="dash-sidebox">${links.map(l => `<a data-info="${esc(l)}">&rarr; ${esc(l)}</a>`).join('')}</div>
    </div>`;
}
function dashControls(V, withEua) {
  const years = ['2026', '2025', '2024', '2023', '2022', '2021', '2020', '2019', '2018'];
  return `<div class="dash-controls">
    <label class="fld"><span>Year</span><select data-v-year>${years.map(y => `<option${y === String(V.year) ? ' selected' : ''}>${y}</option>`).join('')}</select></label>
    ${withEua ? `<label class="fld"><span>EUA cost input</span><span class="eua"><input type="number" min="0" step="1" data-v-eua value="${esc(V.eua)}"><span class="cur">&euro;</span></span></label>` : ''}
  </div>`;
}
// Generic numeric table with an optional leading status dot and negative-value colouring.
function vtable(cols, rows, wide) {
  const cell = (c, r) => {
    const neg = c.neg && Number(r[c.key]) < 0 ? ' neg' : '';
    const dot = c.dot ? `<span class="dot" style="background:${c.dot(r)}"></span>` : '';
    return `<td class="${c.l ? 'l' : ''}${neg}">${dot}${c.fmt ? c.fmt(r[c.key]) : esc(r[c.key])}</td>`;
  };
  return `<div class="tablewrap"><table class="vtable${wide ? ' wide' : ''}">
    <thead><tr>${cols.map(c => `<th class="${c.l ? 'l' : ''}">${c.label}</th>`).join('')}</tr></thead>
    <tbody>${rows.map(r => `<tr>${cols.map(c => cell(c, r)).join('')}</tr>`).join('')}</tbody>
  </table></div>`;
}
function exportV(cols, rows, name) {
  exportCsv(cols.map(c => ({ text: c.label.replace(/<[^>]+>/g, ''), value: r => r[c.key] })), rows, name);
}

const CO2 = 'CO<sub>2</sub>';
function euEtsContent(V) {
  const euaCost = EU_ETS_SUMMARY.eua * (Number(V.eua) || 0);
  const vcols = [
    { key: 'imo', label: 'IMO Nr.', l: true, dot: r => r.mrvCo2 > 0 ? '#5aa64b' : '#b9c4cc' },
    { key: 'name', label: 'Vessel name', l: true },
    { key: 'mrvCo2', label: `EU MRV total ${CO2} [t]`, fmt: v => num(v) },
    { key: 'co2IntoEu', label: `${CO2} into EU [t]`, fmt: v => num(v) },
    { key: 'co2OutEu', label: `${CO2} out of EU [t]`, fmt: v => num(v) },
    { key: 'co2InEu', label: `${CO2} in EU [t]`, fmt: v => num(v) },
    { key: 'etsCo2', label: `EU ETS total ${CO2} [t]`, fmt: v => num(v) },
    { key: 'eua', label: 'EUA [t]', fmt: v => num(v) },
  ];
  state._verVcols = vcols;   // for export
  const summary = `<div class="tablewrap"><table class="vtable">
    <thead><tr><th class="l">Vessels</th><th>EU MRV total ${CO2} [t]</th><th>EU ETS total ${CO2} [t]</th><th>EUA [t]</th><th>EUA cost - estimated [&euro;]</th></tr></thead>
    <tbody><tr><td class="l">Total (${FLEET_COUNT})</td><td>${num(EU_ETS_SUMMARY.mrvCo2)}</td><td>${num(EU_ETS_SUMMARY.etsCo2)}</td><td>${num(EU_ETS_SUMMARY.eua)}</td><td id="euaCostCell">${num(euaCost)}</td></tr></tbody>
  </table></div>`;
  return introBlock([
    "European Union Emissions Trading System (EU ETS) for shipping, is a market-based mechanism implemented by the European Union to reduce greenhouse gas emissions. It aims to regulate and reduce the greenhouse gas emissions from ships operating within the EU's jurisdiction.",
    'This dashboard provides preliminary calculation of the MRV CO2, EU ETS CO2 and EU Allowances (EUA), based on reported MRV data.',
  ], ['EU ETS - Emission Trading System', 'Support (DATE+)'])
    + dashControls(V, true) + statusBar() + `<div class="dash-note">${esc(DASH_NOTE)}</div>`
    + `<h3 class="dash-h">Fleet summary</h3><p class="dash-sub">The table gives you the overview of the MRV CO2 and EU ETS CO2 for your fleet for the selected year.</p>` + summary
    + `<h3 class="dash-h">Vessels</h3><p class="dash-sub">The table gives you the input for calculation of the EU MRV CO2 and EU ETS CO2 for your vessels, based on submitted MRV data.</p>`
    + `<div class="dash-tabbar"><button class="btn" data-export-v="euets">Export</button></div>` + vtable(vcols, EU_ETS_ROWS, true);
}
function fuelEuContent(V) {
  const cols = [
    { key: 'year', label: 'Year', l: true },
    { key: 'imo', label: 'IMO', l: true, dot: r => r.penaltyCost > 0 ? '#d64b3f' : '#5aa64b' },
    { key: 'name', label: 'Vessel name', l: true },
    { key: 'distance', label: 'Distance [nm]', fmt: int },
    { key: 'energy', label: 'FuelEU energy consumption [TJ]', fmt: int },
    { key: 'wtwCo2eq', label: `WtW ${CO2}eq [mt]`, fmt: int },
    { key: 'ghgIntensity', label: `YTD GHG intensity [gCO<sub>2</sub>eq/MJ]`, fmt: v => num(v) },
    { key: 'complianceBalance', label: `Compliance balance [WtW t${CO2}eq]`, fmt: int, neg: true },
    { key: 'penaltyCost', label: 'Penalty cost [EUR]', fmt: int },
  ];
  state._verVcols = cols;
  return introBlock([
    'The FuelEU Maritime regulation is aimed at reducing the carbon footprint of the maritime sector. It promotes the use of renewable and low-carbon fuels for ships, with the goal of decreasing greenhouse gas emissions over time. FuelEU Maritime sets greenhouse gas (GHG) emission intensity requirements on a well-to-wake basis, which includes emissions from the entire lifecycle of the fuel. This dashboard provides preliminary calculation of Energy consumption, WellToWake emissions and compliance balance, based on reported MRV data.',
  ], ['FuelEU Maritime', 'Support (DATE+)'])
    + dashControls(V, false) + statusBar() + `<div class="dash-note">${esc(DASH_NOTE)}</div>`
    + `<h3 class="dash-h">Preliminary FuelEU compliance balance - Vessel</h3><p class="dash-sub">The table provides FuelEU overview for your vessels based on submitted MRV data, for the selected year.</p>`
    + `<div class="dash-tabbar"><button class="btn" data-export-v="fueleu">Export</button></div>` + vtable(cols, FUELEU_ROWS, true);
}

function renderVerifier(sub) {
  const V = state.verifier;
  sub = VERIFIER_TABS.some(([k]) => k === sub) ? sub : 'eu-mrv-ets';
  const body = sub === 'eu-mrv-ets' ? euEtsContent(V) : sub === 'fueleu' ? fuelEuContent(V)
    : '<div class="placeholder">This dashboard is not implemented in this prototype.</div>';
  $('#view').innerHTML = messageBoardHtml('verifier') + `
    <section class="dash">
      <div class="dash-selector">
        <span class="lbl">Fleet selector</span>
        <select><option>My Fleet (${FLEET_COUNT})</option></select>
        <label class="chk"><input type="checkbox"> Show additional vessels with GHG data for your company</label>
      </div>
      <div class="dash-subtabs">${VERIFIER_TABS.map(([k, l]) => `<a href="#private/verifier/${k}"${k === sub ? ' class="active"' : ''}>${l}</a>`).join('')}</div>
      <div id="dashBody">${body}</div>
    </section>`;
  bindMessageBoard('verifier');
  document.querySelectorAll('[data-collapse]').forEach(b => b.onclick = () => b.closest('.collapse').classList.toggle('open'));
  document.querySelectorAll('.dash [data-info]').forEach(a => a.onclick = e => { e.preventDefault(); toast(a.dataset.info); });
  $('[data-v-year]')?.addEventListener('change', e => { V.year = e.target.value; renderVerifier(sub); });
  // Live-update the estimated EUA cost as the price is typed (keeps input focus).
  $('[data-v-eua]')?.addEventListener('input', e => {
    V.eua = e.target.value;
    const cell = $('#euaCostCell'); if (cell) cell.textContent = num(EU_ETS_SUMMARY.eua * (Number(V.eua) || 0));
  });
  document.querySelectorAll('[data-export-v]').forEach(b => b.onclick = () => {
    if (b.dataset.exportV === 'euets') exportV(state._verVcols, EU_ETS_ROWS, 'eu-mrv-ets.csv');
    else exportV(state._verVcols, FUELEU_ROWS, 'fueleu-maritime.csv');
  });
}

/* ===================== Roles & role-specific views ===================== */
// Four user roles from the project document (Tablo 2.3 / 2.4): Company, Verifier, Flag State, Authority.
const NAV_SVG = {
  myfleet: '<svg viewBox="0 0 24 24"><path fill="currentColor" stroke="none" d="M2 14h20l-3 5H5zM6 13l1.6-3.5h8.2L18 13zM9.5 9V6.5h3V9z"/></svg>',
  mycompanies: '<svg viewBox="0 0 24 24"><rect x="3" y="5" width="18" height="14" rx="1"/><path d="M3 10h18M3 14.5h18M8 10v9"/></svg>',
  compliance: '<svg viewBox="0 0 24 24"><path d="M12 4v16M8 20h8M5 7h14M5 7l-3 6.5h6zM19 7l-3 6.5h6zM2 13.5a3 3 0 0 0 6 0M16 13.5a3 3 0 0 0 6 0"/></svg>',
  config: '<svg viewBox="0 0 24 24"><path d="M4 20l9-9M15 4l5 5-3 1-3-3zM4 4l16 16M4 4h3v3"/></svg>',
  support: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/></svg>',
  verifier: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.5 12l2.2 2.2L15.5 9.5"/></svg>',
  verification: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.5 12l2.2 2.2L15.5 9.5"/></svg>',
  flagfleet: '<svg viewBox="0 0 24 24"><path d="M6 3v18M6 4h12l-2.5 3.5L18 11H6"/></svg>',
  oversight: '<svg viewBox="0 0 24 24"><path d="M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6-10-6-10-6z"/><circle cx="12" cy="12" r="3"/></svg>',
  calculator: '<svg viewBox="0 0 24 24"><rect x="5" y="3" width="14" height="18" rx="1"/><path d="M8 7h8M8 11h2M12 11h4M8 15h2M12 15h4"/></svg>',
  quality: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.7 12l2.2 2.2 4.4-4.6"/></svg>',
  mplans: '<svg viewBox="0 0 24 24"><path d="M7 3h7l5 5v13H7z"/><path d="M14 3v5h5M9.5 13l1.8 1.8 3.4-3.6"/></svg>',
  ereports: '<svg viewBox="0 0 24 24"><path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4M9 12h6M9 15h6M9 18h4"/></svg>',
};
const NAV_LABEL = {
  myfleet: 'My Fleet', mycompanies: 'My Companies', compliance: 'Compliance Balances', config: 'Config',
  support: 'Support', verifier: 'Verifier', verification: 'Verification', flagfleet: 'Flag Fleet', oversight: 'Oversight',
  calculator: 'Calculator', quality: 'Data Quality', mplans: 'İzleme Planları', ereports: 'Emisyon Raporları',
};
const ROLES = {
  company:   { who: 'Arkas Denizcilik ve Nakliyat A.S.', sub: 'Company, Config Administrator, ver 12.1.2',
               nav: ['myfleet', 'mycompanies', 'mplans', 'ereports', 'config', 'support', 'verifier', 'calculator', 'quality'], home: '#private/mycompanies' },
  verifier:  { who: 'DNV', sub: 'Verifier, ver 12.1.2',
               nav: ['verification', 'mplans', 'ereports', 'support'], home: '#private/verification' },
  flagstate: { who: 'Republic of Türkiye', sub: 'Flag State, ver 12.1.2',
               nav: ['flagfleet', 'support'], home: '#private/flagfleet' },
  authority: { who: 'Administering Authority', sub: 'Authority / Administrator, ver 12.1.2',
               nav: ['oversight', 'mplans', 'ereports', 'config', 'support'], home: '#private/oversight' },
};
const ROLE_LABEL = { company: 'Company (Şirket)', verifier: 'Verifier (Doğrulayıcı)', flagstate: 'Flag State (Bayrak Devleti)', authority: 'Authority (Kurum)' };

function renderNav() {
  const R = ROLES[state.role];
  $('#privNav').innerHTML = R.nav.map(k => `<a href="#private/${k}" data-nav="${k}">${NAV_SVG[k]}${NAV_LABEL[k]}</a>`).join('');
  $('#welcome').innerHTML = `<b>Welcome ${esc(R.who)}</b><small>${esc(R.sub)}</small>`;
}
function setRole(r) {
  state.role = r;
  if (location.hash === ROLES[r].home) { renderNav(); route(); }
  else location.hash = ROLES[r].home;
}
function openRoleChooser(anchor) {
  popup(anchor, Object.keys(ROLES).map(k => `<div class="item" data-go="${k}">${ROLE_LABEL[k]}${k === state.role ? ' &check;' : ''}</div>`).join(''), setRole);
}

// Status model (Tablo 2.5) → coloured pills.
const MP_PILL = { Draft: 'gray', 'Submitted to Verifier': 'blue', 'Submitted to Authority': 'amber', Approved: 'green' };
const ER_PILL = { Draft: 'gray', 'In quality control': 'teal', 'Submitted to Verifier': 'blue', 'Correction requested': 'red', Verified: 'green', 'Submitted to Authority': 'amber', Accepted: 'green' };
const pill = (status, map) => status ? `<span class="spill ${map[status] || 'gray'}">${esc(status)}</span>` : '';
const DOC_READY = s => ['Verified', 'Submitted to Authority', 'Accepted'].includes(s.erStatus);

// Shared worklist grid (left-aligned, horizontal-scroll on small screens).
function worklist(cols, rows, kind) {
  return `<div class="tablewrap"><table class="vtable left" style="min-width:${120 + cols.length * 130}px">
    <thead><tr><th style="width:120px"></th>${cols.map(c => `<th>${c.label}</th>`).join('')}</tr></thead>
    <tbody>${rows.map(r => `<tr>
      <td class="act"><button class="actbtn split" data-wl="${kind}" data-k="${r.key}">Actions<i></i></button></td>
      ${cols.map(c => `<td>${c.html ? c.html(r) : esc(r[c.key] ?? '')}</td>`).join('')}</tr>`).join('')
      || `<tr><td colspan="${cols.length + 1}">No records found!</td></tr>`}</tbody>
  </table></div>`;
}
const WL_COLS = {
  imo: { label: 'IMO', html: s => esc(s.imo) },
  name: { label: 'Name', html: s => esc(s.name) },
  flag: { label: 'Flag', html: s => flag(s.flag) },
  type: { label: 'Ship Type', html: s => esc(s.type) },
  company: { label: 'Company', html: s => esc(s.companyName) },
  mp: { label: 'MP Status', html: s => pill(s.mpStatus, MP_PILL) },
  er: { label: 'ER Status', html: s => pill(s.erStatus, ER_PILL) },
  doc: { label: 'DoC', html: s => s.docDate ? esc(s.docDate) : '' },
  period: { label: 'Reporting Period', html: s => esc(s.period) },
};
const wcols = (...keys) => keys.map(k => WL_COLS[k]);

/* ---------- Verifier role: monitoring-plan evaluation + emission-report verification (Şekil 3.6–3.7) ---------- */
function renderVerification() {
  // Gerçek sistemde /api/ships zaten yalnız ATANAN gemileri döndürür (sunucu süzer, YG-060)
  const assigned = SHIPS;
  $('#view').innerHTML = messageBoardHtml('verification') + `
    <section class="wsec">
      <h2 class="wsec-title" style="margin-top:14px">Verification — assigned ships</h2>
      <p class="wsec-sub">Ships assigned to your organisation for monitoring-plan evaluation and emission-report verification. You have read-only access to company data and record findings, verification results and the Document of Compliance.</p>
      ${worklist(wcols('imo', 'name', 'flag', 'company', 'mp', 'er', 'period', 'doc'), assigned, 'ver')}
    </section>`;
  bindMessageBoard('verification');
  bindWorklist('ver', assigned);
}
function openVerActions(btn, s) {
  const items = [['mp-review', 'Review Monitoring Plan']];
  if (s.erStatus === 'Submitted to Verifier') items.push(['er-verify', 'Verify emission report (issue DoC)'], ['er-correct', 'Request correction']);
  else items.push(['er-view', 'View emission report']);
  popup(btn, items.map(([go, l]) => `<div class="item" data-go="${go}">${l}</div>`).join(''), go => {
    if (go === 'mp-review') location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`;
    else if (go === 'er-verify') { s.erStatus = 'Verified'; s.docDate = new Date().toLocaleDateString('en-GB').replace(/\//g, '-'); renderVerification(); toast(`${s.name}: verified, DoC issued.`); }
    else if (go === 'er-correct') { s.erStatus = 'Correction requested'; renderVerification(); toast(`${s.name}: correction requested.`); }
    else toast(`Emission report — ${s.name} (${s.erStatus || '—'})`);
  });
}

/* ---------- Flag State role: fleet under the flag + document access (Şekil 3.9) ---------- */
function renderFlagFleet() {
  const fleet = SHIPS.filter(s => s.flag === 'Turkiye');
  $('#view').innerHTML = messageBoardHtml('flagfleet') + `
    <section class="wsec">
      <h2 class="wsec-title" style="margin-top:14px">Flag Fleet — Türkiye</h2>
      <p class="wsec-sub">Ships flying your flag. Review monitoring-plan and emission-report status, and download verified emission reports and Documents of Compliance.</p>
      ${worklist(wcols('imo', 'name', 'type', 'company', 'mp', 'er', 'doc', 'period'), fleet, 'flag')}
    </section>`;
  bindMessageBoard('flagfleet');
  bindWorklist('flag', fleet);
}
function openFlagActions(btn, s) {
  const items = [['view', 'View ship details']];
  if (DOC_READY(s)) items.push(['dl-er', 'Download emission report']);
  if (s.docDate) items.push(['dl-doc', 'Download Document of Compliance']);
  popup(btn, items.map(([go, l]) => `<div class="item" data-go="${go}">${l}</div>`).join(''), go => {
    if (go === 'dl-er') download(`${s.imo}-ER-${s.period}.csv`, new Blob([`IMO,Name,Flag,Reporting Period,ER Status\n${s.imo},${s.name},${s.flag},${s.period},${s.erStatus}`], { type: 'text/csv' }));
    else if (go === 'dl-doc') download(`${s.imo}-DoC.txt`, new Blob([`Document of Compliance\nShip: ${s.name} (IMO ${s.imo})\nReporting period: ${s.period}\nIssued: ${s.docDate}`], { type: 'text/plain' }));
    else toast(`Ship details — ${s.name}`);
  });
}

/* ---------- Authority role: MP approval, ER acceptance, compliance oversight (FG-15, Tablo 2.5) ---------- */
function renderOversight() {
  const all = SHIPS;
  const mpQueue = all.filter(s => s.mpStatus === 'Submitted to Authority');
  const erQueue = all.filter(s => s.erStatus === 'Submitted to Authority');
  const stat = (n, l) => `<div class="stat"><div class="n">${n}</div><div class="l">${l}</div></div>`;
  $('#view').innerHTML = messageBoardHtml('oversight') + `
    <section class="wsec">
      <h2 class="wsec-title" style="margin-top:14px">Oversight</h2>
      <div class="stat-row">
        ${stat(all.length, 'Ships monitored')}
        ${stat(all.filter(s => s.mpStatus === 'Approved').length, 'Monitoring plans approved')}
        ${stat(all.filter(s => DOC_READY(s)).length, 'Emission reports verified')}
        ${stat(all.filter(s => s.docDate).length, 'DoCs issued')}
        ${stat(erQueue.length, 'Reports awaiting acceptance')}
      </div>
      <h3 class="wsec-title">Monitoring plans — pending approval</h3>
      <p class="wsec-sub">Plans submitted to the administering authority for approval.</p>
      ${worklist(wcols('imo', 'name', 'flag', 'company', 'mp', 'period'), mpQueue, 'auth-mp')}
      <h3 class="wsec-title">Emission reports — pending acceptance</h3>
      <p class="wsec-sub">Verified reports submitted to the administering authority (deadline 31 March).</p>
      ${worklist(wcols('imo', 'name', 'flag', 'company', 'er', 'doc', 'period'), erQueue, 'auth-er')}
    </section>`;
  bindMessageBoard('oversight');
  bindWorklist('auth-mp', mpQueue);
  bindWorklist('auth-er', erQueue);
}
function openAuthMpActions(btn, s) {
  popup(btn, '<div class="item" data-go="approve">Approve monitoring plan</div><div class="item" data-go="info">Request further information</div>', go => {
    if (go === 'approve') { s.mpStatus = 'Approved'; renderOversight(); toast(`${s.name}: monitoring plan approved.`); }
    else { s.mpStatus = 'Submitted to Verifier'; renderOversight(); toast(`${s.name}: further information requested.`); }
  });
}
function openAuthErActions(btn, s) {
  popup(btn, '<div class="item" data-go="accept">Accept emission report</div><div class="item" data-go="info">Request information (return for correction)</div>', go => {
    if (go === 'accept') { s.erStatus = 'Accepted'; renderOversight(); toast(`${s.name}: emission report accepted.`); }
    else { s.erStatus = 'Correction requested'; renderOversight(); toast(`${s.name}: returned for correction.`); }
  });
}

// Route the Actions button of each worklist to its role-specific menu.
const WL_ACTIONS = { ver: openVerActions, flag: openFlagActions, 'auth-mp': openAuthMpActions, 'auth-er': openAuthErActions };
function bindWorklist(kind, rows) {
  document.querySelectorAll(`.actbtn[data-wl="${kind}"]`).forEach(b => b.onclick = e => {
    e.stopPropagation();
    WL_ACTIONS[kind](b, rows.find(r => r.key === +b.dataset.k));
  });
}

/* ===================== Emission calculator (EK-2 workbook: A/B/C/D, CO2/CH4/N2O, MRV + ETS) ===================== */
// Applied Tank-to-Wake emission factors (2023/2776 Ek I A.2; TBM/N/A already resolved). methane = slip applies.
const GWP = { ch4: 28, n2o: 265 };
const EF_TABLE = {
  HFO: { label: 'HFO (ISO 8217 RME–RMK)', co2: 3.114, ch4: 0.00005, n2o: 0.00018, methane: false },
  LFO: { label: 'LFO (ISO 8217 RMA–RMD)', co2: 3.151, ch4: 0.00005, n2o: 0.00018, methane: false },
  MDO: { label: 'MDO/MGO (ISO 8217 DMX–DMB)', co2: 3.206, ch4: 0.00005, n2o: 0.00018, methane: false },
  LNG: { label: 'LNG', co2: 2.750, ch4: 0, n2o: 0.00011, methane: true },
  LPGb: { label: 'LPG (Butane)', co2: 3.030, ch4: 0.00005, n2o: 0.00018, methane: false },
  LPGp: { label: 'LPG (Propane)', co2: 3.000, ch4: 0.00005, n2o: 0.00018, methane: false },
  Methanol: { label: 'Methanol (fossil)', co2: 1.375, ch4: 0.00005, n2o: 0.00018, methane: false },
  HVO: { label: 'HVO', co2: 3.115, ch4: 0.00005, n2o: 0.00018, methane: false },
  BioLNG: { label: 'Bio-LNG', co2: 2.750, ch4: 0, n2o: 0.00011, methane: true },
  Biodiesel: { label: 'Biodiesel', co2: 2.834, ch4: 0.00005, n2o: 0.00018, methane: false },
  eLNG: { label: 'e-LNG', co2: 2.750, ch4: 0, n2o: 0.00011, methane: true },
  ediesel: { label: 'e-diesel', co2: 3.206, ch4: 0.00005, n2o: 0.00018, methane: false },
};
// Methane slip Cj (% of fuel mass, at 50% engine load) — only for methane-based fuels.
const CALC_MACHINES = { 'Not applicable': 0, 'LNG Otto (dual-fuel, medium-speed)': 3.1, 'LNG Otto (dual-fuel, slow-speed)': 1.7, 'LNG Diesel (dual-fuel, slow-speed)': 0.2, 'LBSI': 2.6 };
const CAT_FACTOR = { 'EU–EU': 1, 'EU→non-EU': 0.5, 'non-EU→EU': 0.5, 'Within port': 1, 'Out of scope': 0 };

// Core MRV emission formula (2023/2776 Ek I A.1) for one fuel line.
function calcEmissions(fuelKey, mass, machine) {
  const ef = EF_TABLE[fuelKey];
  const cj = ef.methane ? (CALC_MACHINES[machine] || 0) : 0;
  const m = +mass || 0;
  const mNC = m * cj / 100;                       // slipped (unburned) mass — CH4 slip source
  const co2 = (m - mNC) * ef.co2;
  const ch4 = (m - mNC) * ef.ch4 + mNC;           // + CH4_S (= M_i,NC)
  const n2o = (m - mNC) * ef.n2o;
  return { co2, ch4, n2o, co2e: co2 + ch4 * GWP.ch4 + n2o * GWP.n2o };
}
// ETS reduction steps 1.1–1.7 for one line.
function calcEts(em, line, year, ice) {
  const co2 = line.redII ? 0 : em.co2;                                  // 1.2 RED II biomass CO2 × 0
  const gas = co2 + (year >= 2026 ? em.ch4 * GWP.ch4 + em.n2o * GWP.n2o : 0);  // 1.1 CH4/N2O from 2026
  const phase = year <= 2024 ? 0.40 : year === 2025 ? 0.70 : 1;         // 1.7 phase-in
  return gas * (CAT_FACTOR[line.category] ?? 1) * (ice ? 0.95 : 1) * phase;    // 1.3 category, 1.6 ice
}

function newCalc() {
  // Seeded with the GD No.1 §4.7 Example 2 fuels → MRV total 2,017.43 t CO2e.
  return { year: 2026, ice: false, lines: [
    { fuel: 'HFO', machine: 'Not applicable', mass: 100, category: 'EU–EU', redII: false },
    { fuel: 'HVO', machine: 'Not applicable', mass: 200, category: 'EU–EU', redII: false },
    { fuel: 'LNG', machine: 'LNG Otto (dual-fuel, medium-speed)', mass: 300, category: 'EU–EU', redII: false },
  ] };
}

function renderCalculator() {
  const C = state.calc ||= newCalc();
  const fuelOpts = v => Object.entries(EF_TABLE).map(([k, e]) => `<option value="${k}"${k === v ? ' selected' : ''}>${esc(e.label)}</option>`).join('');
  const machOpts = v => Object.keys(CALC_MACHINES).map(m => `<option${m === v ? ' selected' : ''}>${esc(m)}</option>`).join('');
  const catOpts = v => Object.keys(CAT_FACTOR).map(c => `<option${c === v ? ' selected' : ''}>${esc(c)}</option>`).join('');
  const yrOpts = ['2024', '2025', '2026', '2027', '2028'].map(y => `<option${+y === C.year ? ' selected' : ''}>${y}</option>`).join('');

  let tCo2 = 0, tCh4 = 0, tN2o = 0, tCo2e = 0, tEts = 0;
  const rows = C.lines.map((ln, i) => {
    const em = calcEmissions(ln.fuel, ln.mass, ln.machine);
    const ets = calcEts(em, ln, C.year, C.ice);
    tCo2 += em.co2; tCh4 += em.ch4; tN2o += em.n2o; tCo2e += em.co2e; tEts += ets;
    const methane = EF_TABLE[ln.fuel].methane;
    return `<tr>
      <td class="l"><select data-c="fuel" data-i="${i}">${fuelOpts(ln.fuel)}</select></td>
      <td class="l"><select data-c="machine" data-i="${i}"${methane ? '' : ' disabled'}>${machOpts(ln.machine)}</select></td>
      <td><input class="mass" type="number" min="0" step="any" data-c="mass" data-i="${i}" value="${esc(ln.mass)}"></td>
      <td class="l"><select data-c="category" data-i="${i}">${catOpts(ln.category)}</select></td>
      <td><input type="checkbox" data-c="redII" data-i="${i}"${ln.redII ? ' checked' : ''} aria-label="RED II biomass"></td>
      <td>${num(em.co2)}</td><td>${num(em.ch4, 3)}</td><td>${num(em.n2o, 3)}</td><td>${num(em.co2e)}</td><td>${num(ets)}</td>
      <td class="rm"><button data-c="remove" data-i="${i}" title="Remove">×</button></td></tr>`;
  }).join('');

  const v1 = calcEmissions('MDO', 200, 'Not applicable').co2e;
  const v2 = ['HFO:100:Not applicable', 'HVO:200:Not applicable', 'LNG:300:LNG Otto (dual-fuel, medium-speed)']
    .reduce((s, x) => { const [f, m, mc] = x.split(':'); return s + calcEmissions(f, +m, mc).co2e; }, 0);
  const row = (name, got, exp) => { const ok = Math.abs(Math.round(got * 100) / 100 - exp) < 0.005;
    return `<tr><td class="l">${name}</td><td>${num(got)}</td><td>${num(exp)}</td><td class="l"><span class="${ok ? 'ok' : 'bad'}">${ok ? '✓ match' : '✗ differs'}</span></td></tr>`; };

  $('#view').innerHTML = messageBoardHtml('calculator') + `
    <section class="calc-wrap">
      <h2 class="wsec-title" style="margin-top:14px">Emission calculator</h2>
      <p class="wsec-sub">MRV CO₂/CH₄/N₂O and EU ETS calculation per the EK-2 workbook (2023/2776 Ek I; Directive 2003/87/EC Ek II C). Edit the fuel lines; totals and the EUA to surrender update live.</p>
      <div class="calc-params">
        <label>Reporting year<select data-c="year">${yrOpts}</select></label>
        <label class="chk"><input type="checkbox" data-c="ice"${C.ice ? ' checked' : ''}> Ice class IA / IA Super (−5% ETS, until 2030)</label>
      </div>
      <div class="tablewrap"><table class="calc">
        <thead><tr>
          <th class="l">Fuel type</th><th class="l">Machine type (Cj)</th><th>Mass [t]</th><th class="l">Category</th><th>RED II</th>
          <th>CO₂ [t]</th><th>CH₄ [t]</th><th>N₂O [t]</th><th>CO₂e [t]</th><th>ETS CO₂e [t]</th><th></th>
        </tr></thead>
        <tbody>${rows}</tbody>
        <tfoot><tr><td class="l" colspan="5">Total (MRV scope)</td><td>${num(tCo2)}</td><td>${num(tCh4, 3)}</td><td>${num(tN2o, 3)}</td><td>${num(tCo2e)}</td><td>${num(tEts)}</td><td></td></tr></tfoot>
      </table></div>
      <div class="calc-btns" style="margin-top:12px;display:flex;gap:8px;flex-wrap:wrap">
        <button class="btn" data-c="add">Add fuel line</button>
        <button class="btn" data-c="reset">Reset to example</button>
      </div>
      <div class="calc-eua"><div class="n">${int(Math.round(tEts))} EUA</div><div class="l">Allowances to surrender (whole tonnes CO₂e, 30 Sept Y+1)</div></div>
      <div class="card" style="margin:14px 0;padding:14px;border:1px solid var(--input-border);background:#f7fafb">
        <div style="font-weight:600;color:var(--hdr);margin-bottom:8px">MRV-TR sunucusu — gerçek hesap motoru (rapor Böl.4): MRV · ETS · DCS</div>
        <div id="calcServer" class="l">hesaplanıyor…</div>
      </div>
      ${voyagePanelHtml()}
      <div class="valid">
        <h3 class="wsec-title">Formula validation — guidance examples (GD No.1 §4.7)</h3>
        <p class="wsec-sub">The engine must reproduce the guidance benchmarks exactly.</p>
        <table class="valid-t"><thead><tr><th class="l">Example</th><th>Computed [t CO₂e]</th><th>Guidance [t CO₂e]</th><th class="l">Result</th></tr></thead>
          <tbody>${row('Example 1 — 200 t MDO/MGO', v1, 651.02)}${row('Example 2 — HFO 100 + HVO 200 + LNG 300 (Otto)', v2, 2017.43)}</tbody></table>
      </div>
    </section>`;
  bindMessageBoard('calculator');

  const update = (i, key, val) => { if (key === 'remove') C.lines.splice(i, 1); else C.lines[i][key] = val; renderCalculator(); };
  $('#view').querySelectorAll('[data-c][data-i]').forEach(el => {
    const i = +el.dataset.i, key = el.dataset.c;
    const ev = el.tagName === 'INPUT' && el.type !== 'checkbox' ? 'change' : 'click';
    if (key === 'remove') el.onclick = () => update(i, 'remove');
    else el[el.tagName === 'SELECT' ? 'onchange' : el.type === 'checkbox' ? 'onchange' : 'onchange'] =
      () => update(i, key, key === 'redII' ? el.checked : key === 'mass' ? el.value : el.value);
  });
  $('[data-c="year"]').onchange = e => { C.year = +e.target.value; renderCalculator(); };
  $('[data-c="ice"]').onchange = e => { C.ice = e.target.checked; renderCalculator(); };
  $('[data-c="add"]').onclick = () => { C.lines.push({ fuel: 'MDO', machine: 'Not applicable', mass: 0, category: 'EU–EU', redII: false }); renderCalculator(); };
  $('[data-c="reset"]').onclick = () => { state.calc = newCalc(); renderCalculator(); };

  // Aynı yakıt satırlarını GERÇEK backend hesap motoruna gönder (MRV/ETS/DCS)
  (async function serverCompute() {
    const box = document.getElementById('calcServer');
    if (!box) return;
    const fuels = C.lines.map(ln => ({ fuelKey: ln.fuel, mass: +ln.mass || 0, machine: ln.machine, category: ln.category, redII: !!ln.redII }));
    try {
      const r = await api.computeEmissions(fuels, C.year, C.ice);
      box.innerHTML = `<div style="display:flex;gap:32px;flex-wrap:wrap">
        <div><div style="font-size:22px;font-weight:700;color:var(--hdr)">${num(r.mrv)}</div><div class="l">MRV CO₂e [t]</div></div>
        <div><div style="font-size:22px;font-weight:700;color:var(--hdr)">${num(r.ets)}</div><div class="l">ETS CO₂e [t] (${C.year}${C.ice ? ', buz' : ''})</div></div>
        <div><div style="font-size:22px;font-weight:700;color:var(--hdr)">${num(r.dcs)}</div><div class="l">DCS CO₂ [t]</div></div>
      </div>`;
    } catch (e) {
      box.textContent = 'Sunucu hesabı başarısız: ' + ((e && e.message) || e);
    }
  })();

  bindVoyagePanel();
}

/* ---- M3: Calculator → "sefer olarak kaydet" (ortak faaliyet kaydı + izlenebilir hesap) ---- */
// Yalnız Şirket çalışma alanında ve filosunda gemi varsa görünür (sefer POST şirket + sorumluluk ister).
function voyageEligible() {
  return !!(CURRENT_ME && CURRENT_ME.workspace === 'Sirket' && SHIPS.length);
}
function voyagePanelHtml() {
  if (!voyageEligible()) return '';
  const V = state.calcVoyage ||= { imo: '', dep: '', arr: '', depDate: '', arrDate: '', dist: '' };
  if (!V.imo || !SHIPS.some(s => s._imo === V.imo)) V.imo = SHIPS[0]._imo;
  const shipOpts = SHIPS.map(s => `<option value="${esc(s._imo)}"${s._imo === V.imo ? ' selected' : ''}>${esc(s.name)} — IMO ${esc(s._imo)}</option>`).join('');
  const fld = (k, label, type, ph) => `<label class="vf">${label}<input data-v="${k}" type="${type}" value="${esc(V[k] || '')}"${ph ? ` placeholder="${ph}"` : ''}></label>`;
  return `
    <div class="card" style="margin:14px 0;padding:14px;border:1px solid var(--input-border)">
      <div style="font-weight:600;color:var(--hdr);margin-bottom:4px">Seferi kaydet — ortak faaliyet kaydı (YG-028/029)</div>
      <p class="wsec-sub" style="margin:0 0 10px">Yukarıdaki yakıt satırları + yıl/buz, seçili gemiye <b>sefer</b> olarak kaydedilir. Sunucu üç rejimde (MRV/ETS/DCS) <b>değişmez</b> hesaplama kaydı ve SHA-256 girdi anlık görüntüsü üretir (YG-041/042).</p>
      <div class="voyage-form" style="display:flex;gap:10px;flex-wrap:wrap;align-items:flex-end">
        <label class="vf" style="min-width:220px">Gemi<select data-v="imo">${shipOpts}</select></label>
        ${fld('dep', 'Kalkış limanı', 'text', 'BRSSZ')}
        ${fld('arr', 'Varış limanı', 'text', 'NLRTM')}
        ${fld('depDate', 'Kalkış tarihi', 'date')}
        ${fld('arrDate', 'Varış tarihi', 'date')}
        ${fld('dist', 'Mesafe (nm)', 'number')}
        <button class="btn dark" data-v="save">Sefer olarak kaydet</button>
      </div>
      <div id="voySaveMsg" class="l" style="margin-top:8px;min-height:16px"></div>
      <div id="voyList" style="margin-top:10px">kayıtlı seferler yükleniyor…</div>
    </div>`;
}
function voyRecTable(records) {
  if (!records || !records.length) return '<div class="l">(bu sefer için kayıt yok)</div>';
  const short = h => (h || '').slice(0, 10) + '…';
  const rows = records.map(r => `<tr>
    <td class="l">${esc(r.regime)}</td><td>${num(r.total)}</td>
    <td class="l">${esc(r.ruleVersion || '')}</td>
    <td class="l" title="${esc(r.factorSource || '')}">${esc(r.methodVersion || '')}</td>
    <td class="l mono" title="${esc(r.inputHash || '')}">${esc(short(r.inputHash))}</td></tr>`).join('');
  const oneHash = new Set(records.map(r => r.inputHash)).size === 1;
  return `<table class="calc" style="margin-top:4px"><thead><tr>
      <th class="l">Rejim</th><th>Sonuç [t]</th><th class="l">Kural sürümü</th><th class="l">Yöntem</th><th class="l">Girdi özeti (SHA-256)</th>
    </tr></thead><tbody>${rows}</tbody></table>
    <div class="l" style="margin-top:4px">${oneHash ? '✓ üç rejim tek değişmez girdi anlık görüntüsünü paylaşıyor (YG-042)' : ''}</div>`;
}
async function loadVoyages(imo) {
  const box = document.getElementById('voyList');
  if (!box) return;
  if (!imo) { box.innerHTML = ''; return; }
  box.innerHTML = '<span class="l">kayıtlı seferler yükleniyor…</span>';
  try {
    const r = await api.shipVoyages(imo);
    if (!r.voyages.length) { box.innerHTML = '<div class="l">Bu gemi için henüz kayıtlı sefer yok.</div>'; return; }
    box.innerHTML = `<div style="font-weight:600;color:var(--hdr);margin:4px 0 6px">Kayıtlı seferler (${r.count}) — izlenebilir hesap kayıtları</div>` +
      r.voyages.map(v => `<div class="card" style="padding:10px;margin-bottom:8px;background:#f7fafb">
        <div class="l" style="margin-bottom:2px"><b>${esc(v.departurePort || '—')} → ${esc(v.arrivalPort || '—')}</b> · ${esc(v.departureDate)}–${esc(v.arrivalDate)}${v.distanceNm ? ' · ' + num(v.distanceNm) + ' nm' : ''}</div>
        ${voyRecTable(v.records)}</div>`).join('');
  } catch (e) {
    box.innerHTML = '<div class="l">Seferler yüklenemedi: ' + esc((e && e.message) || e) + '</div>';
  }
}
function bindVoyagePanel() {
  if (!voyageEligible()) return;
  const V = state.calcVoyage;
  // Form alanları state'te saklanır → yakıt ızgarası düzenlenince (yeniden render) değerler kaybolmaz.
  document.querySelectorAll('[data-v]').forEach(el => {
    const k = el.dataset.v;
    if (k === 'save') return;
    el.oninput = el.onchange = () => { V[k] = el.value; if (k === 'imo') loadVoyages(V.imo); };
  });
  const btn = document.querySelector('[data-v="save"]');
  if (btn) btn.onclick = async () => {
    const msg = document.getElementById('voySaveMsg');
    const C = state.calc;
    if (!V.depDate || !V.arrDate) { msg.textContent = 'Kalkış ve varış tarihi gerekli.'; return; }
    const fuels = C.lines.filter(ln => +ln.mass > 0)
      .map(ln => ({ fuelKey: ln.fuel, mass: +ln.mass, machine: ln.machine, category: ln.category, redII: !!ln.redII }));
    if (!fuels.length) { msg.textContent = 'En az bir yakıt satırı (kütle > 0) gerekli.'; return; }
    btn.disabled = true; msg.textContent = 'kaydediliyor…';
    try {
      const r = await api.recordVoyage(V.imo, {
        departurePort: V.dep || undefined, arrivalPort: V.arr || undefined,
        departureDate: V.depDate, arrivalDate: V.arrDate,
        distanceNm: V.dist ? +V.dist : undefined,
        etsYear: C.year, iceClass: C.ice, fuels,
      });
      const got = Object.fromEntries(r.records.map(x => [x.regime, num(x.total)]));
      msg.innerHTML = `<span class="ok">✓ sefer kaydedildi</span> — MRV ${got.Mrv || '—'} · ETS ${got.Ets || '—'} · DCS ${got.Dcs || '—'} [t] · girdi özeti ${esc((r.snapshotHash || '').slice(0, 10))}…`;
      toast('Sefer kaydedildi — üç rejimde izlenebilir hesap üretildi');
      await loadVoyages(V.imo);
    } catch (e) {
      msg.innerHTML = '<span class="bad">✗ kaydedilemedi</span> — ' + esc((e && e.message) || e);
    } finally { btn.disabled = false; }
  };
  loadVoyages(V.imo);
}

/* ===================== M4: İzleme Planları — durum makinesi (rapor Tablo 26, YG-021…027) ===================== */
const MP_STATUS_TR = {
  Taslak: 'Taslak', Dogrulayicida: 'Doğrulayıcıda', Degerlendirildi: 'Değerlendirildi',
  Revizyonda: 'Revizyonda', GuncelligiYitirdi: 'Güncelliğini yitirdi', IdareyeSunuldu: 'İdareye sunuldu',
};
const MP_STATUS_PILL = {
  Taslak: 'gray', Dogrulayicida: 'blue', Degerlendirildi: 'teal',
  Revizyonda: 'red', GuncelligiYitirdi: 'gray', IdareyeSunuldu: 'amber',
};
const MP_TRIG_TR = {
  Olusturuldu: 'Oluşturuldu', SurumDegisimi: 'Sürüm değişimi (üstü örtüldü)',
  DogrulayiciyaGonder: 'Doğrulayıcıya gönderildi', Degerlendir: 'Değerlendirildi (olumlu)',
  RevizyonIste: 'Revizyon istendi', RevizyonaAl: 'Revizyona alındı', IdareyeSun: 'İdareye sunuldu',
};
// Tetikleyici → { uç nokta, etiket, bu eylemi yapan rol } (gönderim ≠ doğrulama)
const MPLAN_ACTIONS = {
  DogrulayiciyaGonder: { ep: 'submit', label: 'Doğrulayıcıya gönder', role: 'company' },
  RevizyonaAl:         { ep: 'revise', label: 'Revizyona al', role: 'company' },
  IdareyeSun:          { ep: 'submit-to-authority', label: 'İdareye sun', role: 'company' },
  Degerlendir:         { ep: 'assess', label: 'Değerlendir (olumlu)', role: 'verifier' },
  RevizyonIste:        { ep: 'request-revision', label: 'Revizyon iste', role: 'verifier' },
};
const mpTime = s => { try { return new Date(s).toLocaleString('tr-TR'); } catch (e) { return s; } };

function renderMonitoringPlans() {
  const role = state.role;
  const titleByRole = {
    company: 'İzleme Planları — filonuz',
    verifier: 'İzleme Planları — atandığınız gemiler',
    authority: 'İzleme Planları — size sunulanlar',
  };
  $('#view').innerHTML = messageBoardHtml('mplans') + `
    <section>
      <h2 class="wsec-title" style="margin-top:14px">${esc(titleByRole[role] || 'İzleme Planları')}</h2>
      <p class="wsec-sub">Durum akışı (rapor Tablo 26): Taslak → Doğrulayıcıda → Değerlendirildi → {Revizyonda · İdareye sunuldu}. Gönderim ≠ doğrulama: her geçişi yalnız ilgili taraf yapar; her geçiş ve her izinsiz deneme değişmez olay günlüğüne yazılır.</p>
      ${role === 'company' ? mpCreateBar() : ''}
      <div id="mpList" class="l">yükleniyor…</div>
    </section>`;
  bindMessageBoard('mplans');
  if (role === 'company') bindMpCreate();
  loadMpList();
}

function mpCreateBar() {
  const shipOpts = SHIPS.map(s => `<option value="${esc(s._imo)}">${esc(s.name)} — IMO ${esc(s._imo)}</option>`).join('');
  return `<div class="card" style="padding:12px;margin:8px 0;display:flex;gap:10px;flex-wrap:wrap;align-items:flex-end">
    <label class="vf" style="min-width:230px">Gemi<select id="mpShip">${shipOpts}</select></label>
    <label class="vf">Rejim<select id="mpRegime"><option>Mrv</option><option>Ets</option><option>Dcs</option></select></label>
    <label class="vf" style="min-width:220px">Başlık (opsiyonel)<input id="mpTitle" placeholder="İzleme Planı"></label>
    <button class="btn dark" id="mpCreate">Yeni plan (taslak)</button>
  </div>`;
}
function bindMpCreate() {
  const btn = $('#mpCreate'); if (!btn) return;
  btn.onclick = async () => {
    const imo = $('#mpShip') && $('#mpShip').value, regime = $('#mpRegime').value, title = $('#mpTitle').value.trim() || undefined;
    if (!imo) { toast('Önce filonuza gemi ekleyin'); return; }
    btn.disabled = true;
    try { await api.createPlan(imo, regime, title); toast('İzleme Planı taslağı oluşturuldu'); await loadMpList(); }
    catch (e) { toast((e && e.message) || 'Oluşturulamadı'); }
    finally { btn.disabled = false; }
  };
}

async function loadMpList() {
  const box = document.getElementById('mpList'); if (!box) return;
  box.innerHTML = '<span class="l">yükleniyor…</span>';
  let plans;
  try { plans = (await api.monitoringPlans()).plans; }
  catch (e) { box.innerHTML = '<div class="l">Yüklenemedi: ' + esc((e && e.message) || e) + '</div>'; return; }
  if (!plans.length) { box.innerHTML = '<div class="placeholder">Kayıt yok.</div>'; return; }
  box.innerHTML = plans.map(mpCardSkeleton).join('');
  plans.forEach(p => loadMpCard(p.id)); // detay (olay günlüğü + yetkili eylemler) kart başına yüklenir
}
function mpCardSkeleton(p) {
  return `<div class="card" id="mp-${esc(p.id)}" style="padding:12px;margin-bottom:10px">
    <div style="display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap">
      <div><b>${esc(p.shipName)}</b> · IMO ${esc(p.imo)} · ${esc(p.regime)} · s.${esc(p.version)}${p.title ? ' · ' + esc(p.title) : ''}</div>
      <span class="spill ${MP_STATUS_PILL[p.status] || 'gray'}">${esc(MP_STATUS_TR[p.status] || p.status)}</span>
    </div>
    <div class="mp-body l" style="margin-top:8px">…</div>
  </div>`;
}
async function loadMpCard(id) {
  const card = document.getElementById('mp-' + id); if (!card) return;
  const body = card.querySelector('.mp-body');
  let p;
  try { p = await api.monitoringPlan(id); } catch (e) { body.textContent = 'detay yüklenemedi'; return; }
  const acts = (p.availableTriggers || []).map(t => MPLAN_ACTIONS[t]).filter(a => a && a.role === state.role);
  const btns = acts.map(a => `<button class="btn dark" data-mp-act="${a.ep}" data-mp-id="${esc(id)}">${esc(a.label)}</button>`).join(' ');
  const evs = (p.events || []).map(e => `<tr${e.rejected ? ' style="color:#b13a60"' : ''}>
    <td class="l">${esc(mpTime(e.at))}</td>
    <td class="l">${esc(MP_TRIG_TR[e.trigger] || e.trigger)}${e.rejected ? ' ⛔ reddedildi' : ''}</td>
    <td class="l">${esc(MP_STATUS_TR[e.from] || e.from)} → ${esc(MP_STATUS_TR[e.to] || e.to)}</td>
    <td class="l">${esc(e.actorOrgType)}</td>
    <td class="l">${esc(e.note || '')}</td></tr>`).join('');
  body.innerHTML = `
    ${btns ? `<div style="margin-bottom:8px;display:flex;gap:6px;flex-wrap:wrap">${btns}</div>`
      : (p.terminal ? '<div class="l" style="margin-bottom:6px">Son durum — başka işlem yok.</div>' : '')}
    <details><summary style="cursor:pointer;color:var(--hdr)">Durum olayı günlüğü (${(p.events || []).length})</summary>
      <div class="tablewrap"><table class="calc" style="margin-top:6px">
        <thead><tr><th class="l">Zaman</th><th class="l">İşlem</th><th class="l">Geçiş</th><th class="l">Aktör</th><th class="l">Not</th></tr></thead>
        <tbody>${evs}</tbody></table></div></details>`;
  body.querySelectorAll('[data-mp-act]').forEach(b => b.onclick = () => mpDoAction(b.dataset.mpId, b.dataset.mpAct, b));
}
async function mpDoAction(id, action, btn) {
  btn.disabled = true;
  try { await api.planAction(id, action); toast('İşlem uygulandı'); await loadMpList(); }
  catch (e) { toast((e && e.message) || 'İşlem reddedildi (kayıt altına alındı)'); btn.disabled = false; }
}

/* ===================== M5: Emisyon Raporları — S1–S14 durum makinesi (rapor Tablo 57 / Şekil 26) ===================== */
const ER_STATUS_TR = {
  Taslak: 'Taslak', Gonderildi: 'Gönderildi (kilitli)', Dogrulamada: 'Doğrulamada',
  DuzeltmeIstendi: 'Düzeltme istendi', OlumsuzSonuclandi: 'Olumsuz sonuçlandı',
  Dogrulandi: 'Doğrulandı', IdareyeSunuldu: 'İdareye sunuldu', IdariKararVerildi: 'İdari karar verildi',
};
const ER_STATUS_PILL = {
  Taslak: 'gray', Gonderildi: 'blue', Dogrulamada: 'teal', DuzeltmeIstendi: 'red',
  OlumsuzSonuclandi: 'red', Dogrulandi: 'green', IdareyeSunuldu: 'amber', IdariKararVerildi: 'green',
};
// Tetikleyici → { etiket, rol } (gönderim ≠ doğrulama ≠ idari karar)
const ER_ACTIONS = {
  Gonder:                  { label: 'Gönder (doğrulayıcıya)', role: 'company' },
  YenidenDuzenle:          { label: 'Yeniden düzenle (n+1)', role: 'company' },
  IdareyeSun:              { label: 'İdareye sun', role: 'company' },
  EkBilgiYanitla:          { label: 'Ek bilgi yanıtla', role: 'company' },
  KararSonrasiDuzelt:      { label: 'Karar sonrası düzelt (n+1)', role: 'company' },
  DogrulamayaBasla:        { label: 'Doğrulamaya başla', role: 'verifier' },
  Dogrula:                 { label: 'Doğrula (olumlu)', role: 'verifier' },
  DuzeltmeIste:            { label: 'Düzeltme iste (n+1)', role: 'verifier' },
  OlumsuzSonucla:          { label: 'Olumsuz sonuçlandır', role: 'verifier' },
  EkBilgiIste:             { label: 'Ek bilgi iste', role: 'authority' },
  KararOncesiDuzeltmeIste: { label: 'Karar öncesi düzeltme (n+1)', role: 'authority' },
  IdariKararVer:           { label: 'İdari karar ver', role: 'authority' },
};
const ER_TRIG_TR = {
  Olusturuldu: 'Oluşturuldu', Gonder: 'Gönderildi', DogrulamayaBasla: 'Doğrulamaya alındı',
  DuzeltmeIste: 'Düzeltme istendi', OlumsuzSonucla: 'Olumsuz sonuçlandırıldı', Dogrula: 'Doğrulandı',
  YenidenDuzenle: 'Yeniden düzenlendi', IdareyeSun: 'İdareye sunuldu', EkBilgiIste: 'Ek bilgi istendi',
  EkBilgiYanitla: 'Ek bilgi yanıtlandı', KararOncesiDuzeltmeIste: 'Karar öncesi düzeltme istendi',
  IdariKararVer: 'İdari karar verildi', KararSonrasiDuzelt: 'Karar sonrası düzeltildi',
};

function renderEmissionReports() {
  const role = state.role;
  const titleByRole = {
    company: 'Emisyon Raporları — filonuz',
    verifier: 'Emisyon Raporları — doğrulama iş listeniz',
    authority: 'Emisyon Raporları — size sunulanlar',
  };
  $('#view').innerHTML = messageBoardHtml('ereports') + `
    <section>
      <h2 class="wsec-title" style="margin-top:14px">${esc(titleByRole[role] || 'Emisyon Raporları')}</h2>
      <p class="wsec-sub">Durum akışı (rapor Tablo 57, S1–S14): Taslak → Gönderildi(kilit) → Doğrulamada → {Doğrulandı · Düzeltme · Olumsuz} → İdareye sunuldu → İdari karar. Gönderimde içerik kilitlenir; düzeltme yeni revizyon (n+1) açar; her izinsiz geçiş kaydedilir.</p>
      ${role === 'company' ? erCreateBar() : ''}
      <div id="erList" class="l">yükleniyor…</div>
    </section>`;
  bindMessageBoard('ereports');
  if (role === 'company') bindErCreate();
  loadErList();
}
function erCreateBar() {
  const shipOpts = SHIPS.map(s => `<option value="${esc(s._imo)}">${esc(s.name)} — IMO ${esc(s._imo)}</option>`).join('');
  const yrOpts = ['2024', '2025', '2026', '2027', '2028'].map(y => `<option${y === '2026' ? ' selected' : ''}>${y}</option>`).join('');
  return `<div class="card" style="padding:12px;margin:8px 0">
    <div style="font-weight:600;color:var(--hdr);margin-bottom:4px">Raporu oluştur — seçilen gemi/rejim/dönemin sefer emisyonlarından toplulaştırır</div>
    <p class="wsec-sub" style="margin:0 0 8px">Önce sefer/liman emisyonlarını girin: My Fleet → Actions → Ship → Edit → "Sefer emisyonları".</p>
    <div style="display:flex;gap:10px;flex-wrap:wrap;align-items:flex-end">
      <label class="vf" style="min-width:230px">Gemi<select id="erShip">${shipOpts}</select></label>
      <label class="vf">Rejim<select id="erRegime"><option>Mrv</option><option>Ets</option><option>Dcs</option></select></label>
      <label class="vf">Dönem (yıl)<select id="erPeriod">${yrOpts}</select></label>
      <button class="btn dark" id="erCreate">Yeni rapor (taslak)</button>
    </div>
  </div>`;
}
function bindErCreate() {
  const btn = $('#erCreate'); if (!btn) return;
  btn.onclick = async () => {
    const imo = $('#erShip') && $('#erShip').value;
    if (!imo) { toast('Önce filonuza gemi ekleyin'); return; }
    btn.disabled = true;
    try { await api.createReport(imo, $('#erRegime').value, +$('#erPeriod').value); toast('Emisyon Raporu taslağı oluşturuldu'); await loadErList(); }
    catch (e) { toast((e && e.message) || 'Oluşturulamadı'); }
    finally { btn.disabled = false; }
  };
}
async function loadErList() {
  const box = document.getElementById('erList'); if (!box) return;
  box.innerHTML = '<span class="l">yükleniyor…</span>';
  let reports;
  try { reports = (await api.emissionReports()).reports; }
  catch (e) { box.innerHTML = '<div class="l">Yüklenemedi: ' + esc((e && e.message) || e) + '</div>'; return; }
  if (!reports.length) { box.innerHTML = '<div class="placeholder">Kayıt yok.</div>'; return; }
  box.innerHTML = reports.map(erCardSkeleton).join('');
  reports.forEach(r => loadErCard(r.id));
}
function erCardSkeleton(r) {
  return `<div class="card" id="er-${esc(r.id)}" style="padding:12px;margin-bottom:10px">
    <div style="display:flex;justify-content:space-between;align-items:center;gap:10px;flex-wrap:wrap">
      <div><b>${esc(r.shipName)}</b> · IMO ${esc(r.imo)} · ${esc(r.regime)} · ${esc(r.period)} · rev.${esc(r.revision)} · ${num(r.total)} t</div>
      <span class="spill ${ER_STATUS_PILL[r.status] || 'gray'}">${esc(ER_STATUS_TR[r.status] || r.status)}</span>
    </div>
    <div class="er-body l" style="margin-top:8px">…</div>
  </div>`;
}
async function loadErCard(id) {
  const card = document.getElementById('er-' + id); if (!card) return;
  const body = card.querySelector('.er-body');
  let r;
  try { r = await api.emissionReport(id); } catch (e) { body.textContent = 'detay yüklenemedi'; return; }
  const acts = (r.availableTriggers || []).map(t => { const a = ER_ACTIONS[t]; return a ? { t, ...a } : null; })
    .filter(a => a && a.role === state.role);
  const btns = acts.map(a => `<button class="btn dark" data-er-act="${esc(a.t)}" data-er-id="${esc(id)}">${esc(a.label)}</button>`).join(' ');
  const lock = r.editable ? '<span class="spill green" style="margin-left:6px">düzenlenebilir</span>'
                          : '<span class="spill gray" style="margin-left:6px">🔒 kilitli (rev.' + esc(r.revision) + ')</span>';
  const agg = `<span class="l">Toplam <b>${num(r.total)} t</b> · ${esc(r.sourceVoyages || 0)} sefer emisyonundan toplulaştırıldı</span>`;
  const evs = (r.events || []).map(e => `<tr${e.rejected ? ' style="color:#b13a60"' : ''}>
    <td class="l">${esc(mpTime(e.at))}</td>
    <td class="l">${esc(e.stepCode || '')}</td>
    <td class="l">${esc(ER_TRIG_TR[e.trigger] || e.trigger)}${e.rejected ? ' ⛔ reddedildi' : ''}</td>
    <td class="l">${esc(ER_STATUS_TR[e.from] || e.from)} → ${esc(ER_STATUS_TR[e.to] || e.to)}</td>
    <td class="l">rev.${esc(e.revisionAfter)}</td>
    <td class="l">${esc(e.actorOrgType)}</td></tr>`).join('');
  body.innerHTML = `
    <div style="margin-bottom:8px">${agg}${lock}</div>
    ${btns ? `<div style="margin-bottom:8px;display:flex;gap:6px;flex-wrap:wrap">${btns}</div>` : ''}
    <details><summary style="cursor:pointer;color:var(--hdr)">Durum olayı günlüğü — S1–S14 (${(r.events || []).length})</summary>
      <div class="tablewrap"><table class="calc" style="margin-top:6px">
        <thead><tr><th class="l">Zaman</th><th class="l">Adım</th><th class="l">İşlem</th><th class="l">Geçiş</th><th class="l">Revizyon</th><th class="l">Aktör</th></tr></thead>
        <tbody>${evs}</tbody></table></div></details>`;
  body.querySelectorAll('[data-er-act]').forEach(b => b.onclick = () => erDoAction(b.dataset.erId, b.dataset.erAct, b));
}
async function erDoAction(id, trigger, btn) {
  btn.disabled = true;
  try { await api.reportTransition(id, trigger); toast('İşlem uygulandı'); await loadErList(); }
  catch (e) { toast((e && e.message) || 'İşlem reddedildi (kayıt altına alındı)'); btn.disabled = false; }
}

/* ===================== Data quality control (report Böl. 4.2, Tablo 4.2 — 15 rules SK-01…15) ===================== */
const QC_EU = new Set(['AT','BE','BG','HR','CY','CZ','DK','EE','FI','FR','DE','GR','HU','IE','IT','LV','LT','LU','MT','NL','PL','PT','RO','SK','SI','ES','SE','IS','NO','LI']); // EU + EEA
const QC_PLAN_FUELS = ['HFO','LFO','MDO','MGO','LNG','HVO','BIO DIESEL'];   // fuels declared in the monitoring plan
const QC_LNG_FUELS = ['LNG','Bio-LNG','e-LNG'];
const QC_FUEL_OPTS = ['HFO','LFO','MDO','MGO','LNG','HVO','BIO DIESEL','LPG','Methanol']; // LPG/Methanol are NOT in the plan → trigger SK-11
const QC_MACHINES = ['Not applicable','LNG Otto (dual-fuel, medium-speed)','LNG Otto (dual-fuel, slow-speed)','LNG Diesel (dual-fuel, slow-speed)','LBSI'];
const QC_CATS = ['EU–EU','EU→non-EU','non-EU→EU','Within port','Out of scope'];
const QC_SPEED_MAX = 30, QC_DENS_MIN = 0.82, QC_DENS_MAX = 1.01;
const QC_FD_MEAN = 0.19, QC_FD_STD = 0.12;   // fuel per distance (t/nm): ship's last-12-month distribution
// Rule catalogue: category + default level, for the reference list and the findings labels.
const QC_RULES = [
  ['SK-01','Eksik alan','Kalkış/varış limanı, UTC zaman, yakıt türü veya kütle boş','Hata'],
  ['SK-02','Format hatası','Liman kodu UN/LOCODE değil (2 harf + 3 karakter) veya tarih UTC değil','Hata'],
  ['SK-03','Mantıksal tutarsızlık','Varış zamanı, kalkış zamanından önce veya eşit','Hata'],
  ['SK-04','Mantıksal tutarsızlık','Denizde süre, kalkış–varış arası süreden büyük','Hata'],
  ['SK-05','Mantıksal tutarsızlık','Sefer zinciri kopuk (önceki varış ≠ sonraki kalkış)','Uyarı'],
  ['SK-06','Mantıksal tutarsızlık','Sefer kategorisi liman ülkeleriyle uyumsuz','Hata'],
  ['SK-07','Aykırı değer','Ortalama hız gemi tipi üst sınırını aşıyor','Uyarı'],
  ['SK-08','Hesaplama uyumsuzluğu','Yöntem A dengesi tutmuyor (M ≠ B+D−E−O) veya negatif ROB','Uyarı'],
  ['SK-09','Hesaplama uyumsuzluğu','BDN ile gemi içi ikmal ölçümü farkı toleransı aşıyor','Uyarı'],
  ['SK-10','Aykırı değer','Mesafe başına yakıt, son 12 ay dağılımında aykırı (robust z > 3,5)','Hata'],
  ['SK-11','Mantıksal tutarsızlık','Yakıt türü / emisyon kaynağı izleme planında tanımlı değil','Hata'],
  ['SK-12','Eksik alan','LNG\'de motor tipi (Cj) tanımsız / sertifikalı değer yok','Uyarı'],
  ['SK-13','Aykırı değer','Sıvı petrol yakıtı yoğunluğu 0,82–1,01 t/m³ aralığı dışında','Uyarı'],
  ['SK-14','Mantıksal tutarsızlık','31 Aralık\'ı aşan sefer bölünmemiş','Hata'],
  ['SK-15','Mantıksal tutarsızlık','Yüklü seferde yük = 0 veya balast seferinde yük > 0','Uyarı'],
];
const qcDate = s => { const m = /^(\d{4})-(\d{2})-(\d{2}) (\d{2}):(\d{2})$/.exec((s || '').trim()); return m ? new Date(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5])) : null; };
const qcLoc = s => /^[A-Z]{2}[A-Z0-9]{3}$/.test((s || '').trim());
const qcCountry = s => (s || '').trim().slice(0, 2).toUpperCase();
const qcNum = v => v === '' || v == null ? null : +v;

// Run all 15 rules over the voyage list; returns { findings, byRow, score, grade, errors, warns }.
function qualityCheck(vs) {
  const findings = [];
  vs.forEach((v, i) => {
    const add = (rule, level, msg) => findings.push({ rule, level, i, no: v.no, msg });
    const depD = qcDate(v.depT), arrD = qcDate(v.arrT), mass = qcNum(v.mass);
    // SK-01 missing field
    if (!v.dep || !v.arr || !v.depT || !v.arrT || !v.fuel || mass == null || isNaN(mass))
      add('SK-01', 'error', 'Zorunlu alan boş (liman / UTC zaman / yakıt türü / kütle).');
    // SK-02 format
    if ((v.dep && !qcLoc(v.dep)) || (v.arr && !qcLoc(v.arr))) add('SK-02', 'error', 'Liman kodu UN/LOCODE biçiminde değil (2 harf + 3 karakter).');
    else if ((v.depT && !depD) || (v.arrT && !arrD)) add('SK-02', 'error', 'Tarih UTC biçiminde değil (YYYY-MM-DD HH:MM).');
    // SK-03 arrival before departure
    if (depD && arrD && arrD <= depD) add('SK-03', 'error', 'Varış zamanı, kalkış zamanından önce veya ona eşit.');
    // SK-04 sea time > voyage time
    if (depD && arrD && arrD > depD) { const h = (arrD - depD) / 3.6e6; if (qcNum(v.seaT) > h + 0.01) add('SK-04', 'error', `Denizde süre (${v.seaT} s) sefer süresinden (${h.toFixed(1)} s) büyük.`); }
    // SK-05 broken voyage chain
    if (i > 0) { const p = vs[i - 1]; if (p.arr && v.dep && p.arr !== v.dep) add('SK-05', 'warn', `Sefer zinciri kopuk: önceki varış ${p.arr} ≠ bu kalkış ${v.dep}.`); }
    // SK-06 category vs port countries
    if (v.dep && v.arr && qcLoc(v.dep) && qcLoc(v.arr) && v.cat) {
      const de = QC_EU.has(qcCountry(v.dep)), ae = QC_EU.has(qcCountry(v.arr));
      const exp = v.dep === v.arr ? 'Within port' : de && ae ? 'EU–EU' : de && !ae ? 'EU→non-EU' : !de && ae ? 'non-EU→EU' : 'Out of scope';
      if (exp !== v.cat) add('SK-06', 'error', `Kategori uyumsuz: beklenen "${exp}", girilen "${v.cat}".`);
    }
    // SK-07 speed outlier
    if (qcNum(v.dist) > 0 && qcNum(v.seaT) > 0) { const sp = +v.dist / +v.seaT; if (sp > QC_SPEED_MAX) add('SK-07', 'warn', `Ortalama hız ${sp.toFixed(1)} kn, üst sınırı (${QC_SPEED_MAX} kn) aşıyor.`); }
    // SK-08 method A balance
    if (v.method === 'A' && mass != null && !isNaN(mass) && [v.B, v.D, v.E, v.O].every(x => x !== '' && x != null)) {
      const mc = +v.B + +v.D - +v.E - +v.O;
      if (Math.abs(mass - mc) > 0.5) add('SK-08', 'warn', `Yöntem A dengesi tutmuyor: M=${mass} ≠ B+D−E−O=${mc.toFixed(1)}.`);
      if (+v.B < 0 || +v.E < 0) add('SK-08', 'warn', 'Negatif ROB değeri.');
    }
    // SK-09 BDN vs onboard bunkering
    if (qcNum(v.bdn) > 0 && qcNum(v.D) > 0) { const d = Math.abs(+v.bdn - +v.D) / +v.bdn; if (d > 0.05) add('SK-09', 'warn', `BDN (${v.bdn} t) ile ölçülen ikmal (${v.D} t) farkı %${(d * 100).toFixed(0)}, toleransı (%5) aşıyor.`); }
    // SK-10 fuel/distance outlier
    if (mass != null && !isNaN(mass) && qcNum(v.dist) > 0) { const fd = mass / +v.dist, z = Math.abs(fd - QC_FD_MEAN) / QC_FD_STD; if (z > 3.5) add('SK-10', 'error', `Mesafe başına yakıt ${fd.toFixed(2)} t/nm, son 12 ay dağılımında aykırı (z=${z.toFixed(1)}).`); }
    // SK-11 fuel not in monitoring plan
    if (v.fuel && !QC_PLAN_FUELS.includes(v.fuel)) add('SK-11', 'error', `Yakıt türü "${v.fuel}" izleme planında tanımlı değil.`);
    // SK-12 LNG machine type (Cj) undefined
    if (QC_LNG_FUELS.includes(v.fuel) && (!v.machine || v.machine === 'Not applicable')) add('SK-12', 'warn', 'LNG tüketiminde motor tipi (Cj) tanımsız / sertifikalı değer yok.');
    // SK-13 density range (non-LNG liquid fuels)
    if (v.fuel && !QC_LNG_FUELS.includes(v.fuel) && qcNum(v.density) > 0 && (+v.density < QC_DENS_MIN || +v.density > QC_DENS_MAX)) add('SK-13', 'warn', `Yakıt yoğunluğu ${v.density} t/m³, 0,82–1,01 aralığı dışında.`);
    // SK-14 year-crossing voyage not split
    if (depD && arrD && depD.getUTCFullYear() !== arrD.getUTCFullYear()) add('SK-14', 'error', '31 Aralık’ı aşan sefer bölünmemiş.');
    // SK-15 laden/ballast cargo mismatch
    if (v.condition === 'Laden' && qcNum(v.cargo) === 0) add('SK-15', 'warn', 'Yüklü seferde taşınan yük = 0.');
    if (v.condition === 'Ballast' && qcNum(v.cargo) > 0) add('SK-15', 'warn', `Balast seferinde yük > 0 (${v.cargo}).`);
  });
  const byRow = vs.map((_, i) => { const f = findings.filter(x => x.i === i); return f.some(x => x.level === 'error') ? 'error' : f.length ? 'warn' : 'ok'; });
  const errors = findings.filter(f => f.level === 'error').length, warns = findings.filter(f => f.level === 'warn').length;
  const score = errors ? null : Math.max(0, 100 - 2 * warns);
  const grade = errors ? '—' : score >= 90 ? 'A' : score >= 75 ? 'B' : 'C';
  return { findings, byRow, score, grade, errors, warns };
}

function newQuality() {
  // Sample voyages seeded so each of the 15 rules fires at least once (V01 is clean).
  const base = { method: 'A', B: 85, D: 150, E: 79, O: 0, bdn: 150, machine: 'Not applicable', density: 0.88, condition: 'Laden' };
  return { voyages: [
    { no: 'V01', dep: 'NLRTM', arr: 'DEHAM', depT: '2026-03-01 06:00', arrT: '2026-03-02 14:00', dist: 305, seaT: 30, cat: 'EU–EU', fuel: 'MDO', mass: 156, cargo: 42000, ...base },
    { no: 'V02', dep: 'USNYC', arr: 'FRLEH', depT: '2026-03-05 08:00', arrT: '2026-03-14 20:00', dist: 3300, seaT: 220, cat: 'EU–EU', fuel: 'HFO', mass: 509, cargo: 38000, ...base, B: 164.9, D: 150, E: 118, O: 0, bdn: 150, density: 0.96 },
    { no: 'V03', dep: 'FRLEH', arr: 'ESVLC', depT: '2026-03-16 10:00', arrT: '2026-03-15 08:00', dist: 1100, seaT: 70, cat: 'EU–EU', fuel: 'MDO', mass: 210, cargo: 40000, ...base, density: 0.78 },
    { no: 'V04', dep: 'ESVLC', arr: 'ITGOA', depT: '2026-03-20 06:00', arrT: '2026-03-20 16:00', dist: 700, seaT: 10, cat: 'EU–EU', fuel: 'LNG', mass: 60, cargo: 40000, ...base, machine: 'Not applicable', density: 0 },
    { no: 'V05', dep: 'ITGOA', arr: 'GRPIR', depT: '2026-12-28 12:00', arrT: '2027-01-03 06:00', dist: 1050, seaT: 130, cat: 'EU–EU', fuel: 'MDO', mass: 205, cargo: 0, ...base, condition: 'Laden' },
    { no: 'V06', dep: 'GRPIR', arr: 'ROTT', depT: '2027-01-03 06:00', arrT: '2027-01-04 06:00', dist: 300, seaT: 40, cat: 'EU–EU', fuel: 'LPG', mass: '', cargo: 30000, ...base },
    { no: 'V07', dep: 'GRPIR', arr: 'ITGOA', depT: '2027-01-06 06:00', arrT: '2027-01-07 12:00', dist: 100, seaT: 30, cat: 'EU–EU', fuel: 'MDO', mass: 300, cargo: 36000, ...base, B: 100, D: 56, E: 80, O: 0, bdn: 50 },
  ] };
}

const QC_COLS = [['dep', 'Kalkış', 60], ['arr', 'Varış', 60], ['depT', 'Kalkış (UTC)', 132], ['arrT', 'Varış (UTC)', 132],
  ['dist', 'Mesafe', 56], ['seaT', 'Deniz s.', 56], ['cat', 'Kategori', 110], ['fuel', 'Yakıt', 92], ['machine', 'Makine (Cj)', 150],
  ['mass', 'Kütle', 56], ['bdn', 'BDN', 50], ['density', 'Yoğ.', 50], ['cargo', 'Yük', 64], ['condition', 'Durum', 80]];
const QC_SELECTS = { cat: QC_CATS, fuel: QC_FUEL_OPTS, machine: QC_MACHINES, condition: ['Laden', 'Ballast'] };

function renderQuality() {
  if (!state.quality) state.quality = newQuality();
  const vs = state.quality.voyages;
  const cell = (v, i, key) => QC_SELECTS[key]
    ? `<select data-f="${key}" data-i="${i}">${options(QC_SELECTS[key], v[key], true)}</select>`
    : `<input data-f="${key}" data-i="${i}" value="${esc(v[key])}">`;
  const table = `<table class="qc-grid"><thead><tr><th>Sefer</th>${QC_COLS.map(c => `<th style="min-width:${c[2]}px">${c[1]}</th>`).join('')}
      <th>BDEO</th><th>Durum</th></tr></thead><tbody>${vs.map((v, i) => `
      <tr><td class="no">${esc(v.no)}</td>${QC_COLS.map(c => `<td>${cell(v, i, c[0])}</td>`).join('')}
        <td><div class="qc-bdeo">${['B', 'D', 'E', 'O'].map(k => `<input class="s" data-f="${k}" data-i="${i}" value="${esc(v[k])}" title="${k}">`).join('')}</div></td>
        <td><span class="qc-badge" data-row="${i}">·</span></td></tr>`).join('')}</tbody></table>`;
  $('#view').innerHTML = messageBoardHtml('quality') + `
    <section class="wsec">
      <h2 class="wsec-h">Voyage data &amp; Data quality control</h2>
      <p class="wsec-sub">Sefer verisi girildiğinde <b>15 kalite kuralı (SK-01…SK-15, rapor Tablo 4.2)</b> anında çalışır; eksik/hatalı alanları işaretler, düzeltme önerir ve rapora <b>0–100 kalite puanı</b> verir. Hücreleri değiştirip bulguların anlık güncellendiğini görebilirsiniz. (BDEO = Yöntem A için ROB başı / ikmal / ROB sonu / geri boşaltma.)</p>
      <div class="qc-scroll">${table}</div>
      <div class="formbtns"><button class="btn" id="qcReset">Reset sample data</button></div>
      <div id="qcResult"></div>
      <details class="qc-ref"><summary>15 kontrol kuralının tam listesi (Tablo 4.2)</summary>
        <table class="qc-findings"><thead><tr><th>Kural</th><th>Kategori</th><th>Kontrol</th><th>Seviye</th></tr></thead>
          <tbody>${QC_RULES.map(r => `<tr><td>${r[0]}</td><td>${esc(r[1])}</td><td>${esc(r[2])}</td><td class="lv">${r[3]}</td></tr>`).join('')}</tbody></table>
      </details>
    </section>`;
  bindMessageBoard('quality');

  const refresh = () => {
    const r = qualityCheck(vs);
    $('#view').querySelectorAll('.qc-badge[data-row]').forEach(b => {
      const st = r.byRow[+b.dataset.row];
      b.className = 'qc-badge ' + st;
      b.textContent = st === 'error' ? 'Hata' : st === 'warn' ? 'Uyarı' : 'OK';
    });
    const sorted = r.findings.slice().sort((a, b) => (a.level === b.level ? 0 : a.level === 'error' ? -1 : 1));
    $('#qcResult').innerHTML = `
      <div class="qc-score">
        <div class="qc-num ${r.errors ? 'bad' : r.grade === 'A' ? 'ok' : 'mid'}">${r.score == null ? '—' : r.score}</div>
        <div><div class="qc-grade">Kalite notu: <b>${r.grade}</b>${r.score == null ? ' (açık Hata varken puan hesaplanmaz, rapor gönderilemez)' : r.grade === 'A' ? ' — doğrulamaya hazır' : r.grade === 'B' ? ' — bulgu listesiyle doğrulayıcıya sunulur' : ' — gönderim öncesi gözden geçirin'}</div>
          <div class="qc-count"><span class="qc-badge error">${r.errors} Hata</span> <span class="qc-badge warn">${r.warns} Uyarı</span></div></div>
      </div>
      ${sorted.length ? `<table class="qc-findings"><thead><tr><th>Kural</th><th>Seviye</th><th>Sefer</th><th>Açıklama</th></tr></thead>
        <tbody>${sorted.map(f => `<tr><td>${f.rule}</td><td class="lv"><span class="qc-badge ${f.level}">${f.level === 'error' ? 'Hata' : 'Uyarı'}</span></td><td>${esc(f.no)}</td><td>${esc(f.msg)}</td></tr>`).join('')}</tbody></table>`
        : '<p class="qc-clean">✓ Bulgu yok — tüm 15 kural geçti.</p>'}`;
  };
  $('#view').querySelector('.qc-grid').addEventListener('input', e => {
    const el = e.target; if (!el.dataset.f) return;
    vs[+el.dataset.i][el.dataset.f] = el.value; refresh();
  });
  $('#qcReset').onclick = () => { state.quality = newQuality(); renderQuality(); };
  refresh();
}

/* ===================== Router ===================== */
const ROLE_RENDER = { verification: renderVerification, flagfleet: renderFlagFleet, oversight: renderOversight, calculator: renderCalculator, quality: renderQuality, mplans: renderMonitoringPlans, ereports: renderEmissionReports };
function route() {
  closeMenu();
  tip.classList.remove('show');
  document.querySelectorAll('header.top').forEach(h => h.classList.remove('navopen'));
  const parts = (location.hash.replace(/^#/, '') || ROLES[state.role].home.replace(/^#/, '')).split('/');
  document.body.classList.toggle('public', parts[0] === 'public');
  if (parts[0] === 'public') return renderPublic(parts[1] || 'eumrv');
  renderNav();
  const section = parts[1] || ROLES[state.role].home.split('/')[1];
  document.querySelectorAll('#privNav a').forEach(a => a.classList.toggle('active', a.dataset.nav === section));

  if (section === 'mycompanies' && parts[2] === 'company') renderCompany(parts[3], parts[4]);
  else if (section === 'myfleet' && parts[2] === 'ship' && parts[4] === 'edit') renderShipEdit(parts[3], parts[5]);
  else if (section === 'myfleet' && parts[2] === 'ship' && parts[4] === 'monitoring-plan') renderMonitoringPlan(parts[3], parts[5], parts[6]);
  else if (section === 'verifier') renderVerifier(parts[2]);
  else if (ROLE_RENDER[section]) ROLE_RENDER[section]();
  else if (LIST_PAGES[section]) renderListPage(section);
  else {
    $('#view').innerHTML = messageBoardHtml(section) + `<div class="placeholder">${esc(section.toUpperCase())} — this section is not implemented yet.</div>`;
    bindMessageBoard(section);
  }
}
window.addEventListener('hashchange', () => { state.editingVerifier = false; state.mpEdit = null; state.mpSub = null; route(); });

document.querySelectorAll('.navtoggle').forEach(b => b.onclick = e => {
  e.stopPropagation();
  b.closest('header').classList.toggle('navopen');
});
// ===================== GERÇEK kimlik + veri (MRV-TR backend) =====================
// Sahte rol anahtarı yerine gerçek giriş: kim olduğun (çalışma alanın) rolü belirler.
const WS_ROLE = { Sirket: 'company', Dogrulayici: 'verifier', YetkiliIdare: 'authority', SistemYonetimi: 'authority' };
const WS_LABEL = { Sirket: 'Şirket', Dogrulayici: 'Doğrulayıcı', YetkiliIdare: 'Yetkili İdare', SistemYonetimi: 'Sistem Yönetimi' };
let CURRENT_ME = null;

function applyUser(me) {
  const role = WS_ROLE[me.workspace] || 'company';
  state.role = role;
  ROLES[role].who = me.organizationName || me.userName;
  ROLES[role].sub = WS_LABEL[me.workspace] || '';
  if (role === 'company') ROLES.company.home = '#private/myfleet'; // gerçek veri burada
}

// Gerçek gemiyi prototip satır şekline eşle (grid birebir aynı görünsün)
function mapRealShip(s, i, me, assignments, companyName) {
  return {
    id: 16600 + i, mpId: 73900 + i, key: i, imo: s.imo, name: s.name,
    flag: s.flag || '', type: s.shipType || '', period: '', periodNote: '',
    company: '', companyName: companyName || '',
    verifier: (assignments || []).map(a => a.verifierName).join(', '),
    _assignments: assignments || [], _imo: s.imo,
    inFleet: true, gt: null, mp: '', er: '', report: '', vr: '',
    feuRp: '', feuVr: '', feuMp: '', doc: '', scope: '', mpStatus: '', erStatus: '', docDate: '', alert: '',
  };
}
// Gemileri GERÇEK backend'den yükle (sunucu role/kuruma göre süzer):
//  Şirket → /api/fleet (kendi filosu + atamalar) · Doğrulayıcı → /api/ships (atandığı gemiler)
//  Yetkili idare → /api/ships (yalnız sunulmuş rapor; şimdilik 0, M6)
async function loadRealShips(me) {
  try {
    let list;
    if (me.workspace === 'Sirket') {
      const r = await api.fleet();
      list = r.ships.map((s, i) => mapRealShip(s, i, me, s.assignments, me.organizationName));
    } else {
      const r = await api.ships();
      list = r.ships.map((s, i) => mapRealShip(s, i, me, [], ''));
    }
    SHIPS.length = 0;
    list.forEach(x => SHIPS.push(x));
  } catch (e) { /* backend erişilemezse prototip verisi kalsın */ }
}

async function enterPrivate(me) {
  CURRENT_ME = me;
  applyUser(me);
  await loadRealShips(me);
  if (!location.hash || location.hash.indexOf('#public') === 0) location.hash = ROLES[state.role].home;
  else route();
}
async function doLogout() {
  try { await api.logout(); } catch (e) {}
  location.hash = '#public/eumrv';
  route();
}
function openLogin() {
  const demos = [['sirket', 'Şirket — Örnek Denizcilik A.Ş.'], ['digersirket', 'Şirket — Diğer Denizcilik A.Ş.'],
    ['dogrulayici', 'Doğrulayıcı'], ['idare', 'Yetkili İdare'], ['sistem', 'Sistem Yönetimi']];
  const body = `
    <div class="form-row"><label for="loginUser">Kullanıcı adı</label>
      <div class="fr-field"><input type="text" id="loginUser"></div></div>
    <div class="form-row"><label for="loginPass">Parola</label>
      <div class="fr-field"><input type="password" id="loginPass"></div></div>
    <p id="loginErr" style="color:#b13a60;margin:6px 0 0;min-height:16px"></p>
    <div style="margin-top:8px">
      <div style="font-size:12px;color:var(--muted);margin-bottom:6px">Demo kullanıcıları (parola: Deneme!123)</div>
      ${demos.map(([u, l]) => `<button type="button" class="btn dark" data-u="${u}" style="display:block;width:100%;text-align:left;margin-bottom:4px">${l}</button>`).join('')}
    </div>`;
  const foot = `<button class="btn dark" id="loginGo">Giriş yap</button><button class="btn" id="loginCancel">Kapat</button>`;
  const m = modal('MRV-TR — Giriş', body, foot);
  const go = async (u, p) => {
    try { const me = await api.login(u, p); m.close(); await enterPrivate(me); }
    catch (err) { $('#loginErr').textContent = (err && err.message) || 'Giriş başarısız'; }
  };
  $('#loginGo').onclick = () => go($('#loginUser').value.trim(), $('#loginPass').value);
  $('#loginCancel').onclick = m.close;
  $('#loginPass').addEventListener('keydown', e => { if (e.key === 'Enter') go($('#loginUser').value.trim(), $('#loginPass').value); });
  m.el.querySelectorAll('[data-u]').forEach(b => b.onclick = () => go(b.dataset.u, 'Deneme!123'));
  $('#loginUser').focus();
}

// Filoyu gerçek /api/fleet'ten yeniden yükle + grid'i tazele (atama/dönem değişince)
async function reloadFleet() {
  if (CURRENT_ME) await loadRealShips(CURRENT_ME);
  renderListPage('myfleet');
}
// Gemi ekle (yeni sorumluluk dönemi) → /api/fleet/ships
function openAddShip() {
  const body = `
    <div class="form-row"><label for="asImo">IMO No</label><div class="fr-field"><input id="asImo" maxlength="10" placeholder="7–10 hane"></div></div>
    <div class="form-row"><label for="asName">Gemi adı</label><div class="fr-field"><input id="asName"></div></div>
    <div class="form-row"><label for="asType">Gemi tipi</label><div class="fr-field"><input id="asType" placeholder="(opsiyonel)"></div></div>
    <div class="form-row"><label for="asFlag">Bayrak</label><div class="fr-field"><input id="asFlag" placeholder="(opsiyonel)"></div></div>
    <p id="asErr" style="color:#b13a60;margin:6px 0 0;min-height:16px"></p>`;
  const m = modal('Gemi ekle (filoya)', body, `<button class="btn dark" id="asGo">Ekle</button><button class="btn" id="asCancel">Kapat</button>`);
  $('#asCancel').onclick = m.close;
  $('#asGo').onclick = async () => {
    try {
      await api.registerShip({ imo: $('#asImo').value.trim(), name: $('#asName').value.trim(),
        shipType: $('#asType').value.trim() || undefined, flag: $('#asFlag').value.trim() || undefined });
      m.close(); await reloadFleet(); toast('Gemi filoya eklendi');
    } catch (e) { $('#asErr').textContent = (e && e.message) || 'Eklenemedi'; }
  };
}
// Doğrulayıcı ata → yalnız o rejimde AKTİF 'Yetkili' kuruluşlar listelenir
async function openAssignVerifier(s) {
  let verifiers = [];
  try { verifiers = (await api.authorizedVerifiers()).verifiers || []; } catch (e) {}
  if (!verifiers.length) { toast('Atanabilir yetkili doğrulayıcı yok'); return; }
  const regimesFor = id => (verifiers.find(v => v.id === id) || {}).regimes || [];
  const body = `
    <div class="form-row"><label for="avVer">Doğrulayıcı</label><div class="fr-field"><select id="avVer">${verifiers.map(v => `<option value="${v.id}">${esc(v.name)}</option>`).join('')}</select></div></div>
    <div class="form-row"><label for="avReg">Rejim</label><div class="fr-field"><select id="avReg"></select></div></div>
    <p id="avErr" style="color:#b13a60;margin:6px 0 0;min-height:16px"></p>`;
  const m = modal(`Doğrulayıcı ata — ${esc(s.name)}`, body, `<button class="btn dark" id="avGo">Ata</button><button class="btn" id="avCancel">Kapat</button>`);
  const fillReg = () => { $('#avReg').innerHTML = regimesFor($('#avVer').value).map(rg => `<option value="${rg}">${rg}</option>`).join(''); };
  $('#avVer').onchange = fillReg; fillReg();
  $('#avCancel').onclick = m.close;
  $('#avGo').onclick = async () => {
    try { await api.assignVerifier(s._imo, $('#avVer').value, $('#avReg').value); m.close(); await reloadFleet(); toast('Doğrulayıcı atandı'); }
    catch (e) { $('#avErr').textContent = (e && e.message) || 'Atanamadı'; }
  };
}

$('#logoutBtn').onclick = () => doLogout();
$('#pubLogin').onclick = e => { e.stopPropagation(); openLogin(); };
$('#menuBtn').onclick = e => { e.stopPropagation(); popup(e.currentTarget, '<div class="item" data-go="logout">Çıkış</div>', k => { if (k === 'logout') doLogout(); }); };

// Açılışta gerçek oturumu sor: varsa özel alan, yoksa public + giriş
api.me().then(me => {
  if (me) enterPrivate(me);
  else { if (!location.hash) location.hash = '#public/eumrv'; route(); }
}).catch(() => route());
}
