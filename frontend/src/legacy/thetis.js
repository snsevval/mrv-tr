// @ts-nocheck
/* index.html THETIS-MRV prototipinden BİREBİR taşındı. Görsel/davranış 1:1. */
import { api, OFFLINE_MESSAGE } from '../api'
import { pdfTable, pdfFromHtml, pdfFromElement } from './pdf.js'
import { t as i18n, originalText, sameText, toOriginal } from './i18n.js'
import { loadLand, seaRoute } from './searoute.js'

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
// H44: rejim kodu yerine görünen ad
const REGIME_LABEL = { Mrv: 'MRV', Ets: 'ETS', Dcs: 'DCS', FuelEu: 'FuelEU' };
const SHIP_TYPES = ['Bulk carrier', 'Chemical tanker', 'Combination carrier', 'Container ship', 'Container/ro-ro cargo ship', 'Gas carrier', 'General cargo ship',
                    'LNG carrier', 'Oil tanker', 'Other ship types', 'Passenger ship', 'Refrigerated cargo carrier', 'Ro-pax ship', 'Ro-ro ship', 'Vehicle carrier'];
const ER_STATUSES = ['Draft', 'Submitted to Verifier', 'Verified as Satisfactory', 'Not Compliant', 'Under Revision', 'Submitted to Administering Authority'];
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

// Public FAQ (text taken from the real site). H11: bağlantılar gerçek adrese gider — web adresi yeni sekmede,
// e-posta adresi e-posta istemcisinde; XML belgeleri (şema, örnekler, açıklama) indirme paketinde.
const pub = (text, dest) => /^https?:/.test(dest) ? `<a href="${esc(dest)}" target="_blank" rel="noopener">${esc(text)}</a>`
  : /@/.test(dest) ? `<a href="mailto:${esc(dest)}">${esc(text)}</a>`
  : `<a href="/downloads/Bulk_Upload_Material.zip" download="Bulk_Upload_Material.zip" title="${esc(dest)}">${esc(text)}</a>`;
// Support › XML dosyası hazırlama malzemesi (XSD, örnekler, kod listeleri) — tools/build_bulk_upload_material.py
const BULK_MATERIAL = '<a href="/downloads/Bulk_Upload_Material.zip" download="Bulk_Upload_Material.zip">here</a>';
// MRV-TR destek adresi: sunucudaki App:SupportEmail (GET /api/public/info); gelene kadar yer tutucu
const SITE = { support: 'destek@mrv-tr.local' };
const supportMail = () => `<a class="support-mail" href="mailto:${esc(SITE.support)}">${esc(SITE.support)}</a>`;
fetch('/api/public/info').then(r => r.ok ? r.json() : null).then(j => {
  if (!j?.supportEmail) return;
  SITE.support = j.supportEmail;
  document.querySelectorAll('a.support-mail').forEach(a => { a.href = 'mailto:' + j.supportEmail; a.textContent = j.supportEmail; });
}).catch(() => {});
const FAQ_ITEMS = () => [
  { q: 'What to do in case I need support?',
    a: `<p>The first step is to understand what type of support you need. Legal/interpretative questions shall be addressed to the national Administering Authority, while those related to the MRV-TR system will be addressed by the MRV-TR support team.</p>` },
  { q: 'Where can I get information on the Legal Regulations?',
    a: `<p>The national legislation can be consulted in the official Legislation Information System of the Republic of Türkiye:<br>${pub('Mevzuat Bilgi Sistemi', 'https://www.mevzuat.gov.tr')}</p>
       <p>Climate policy of Türkiye:<br>${pub('İklim Değişikliği Başkanlığı', 'https://iklim.gov.tr')}</p>
       <p>Maritime administration of Türkiye:<br>${pub('Denizcilik Genel Müdürlüğü', 'https://denizcilik.uab.gov.tr')}</p>
       <p>Information related to the EU MRV regulatory framework can be found in the European Commission's official webpage:<br>${pub('Reducing emissions from the shipping sector - European Commission', 'https://climate.ec.europa.eu/eu-action/transport/reducing-emissions-shipping-sector_en')}</p>
       <p>Information related to the FuelEU regulatory framework can be found in the European Commission's official webpage:<br>${pub('Decarbonising maritime transport – FuelEU Maritime - European Commission', 'https://transport.ec.europa.eu/transport-modes/maritime/decarbonising-maritime-transport-fueleu-maritime_en')}</p>` },
  { q: 'Where can I get information on MRV-TR system?',
    a: `<p>A step-by-step user guide is available inside the system: after logging in, use the Guide button in the bottom corner of the screen.</p>
       <p>Supporting material for building XML files to be uploaded in the system can be found ${BULK_MATERIAL}.<br>
       Please note that the system is not supporting web services. The XML files should be generated outside the system and uploaded through the system interface.</p>` },
  { q: 'To whom can I address questions on the EU MRV Regulation, EU ETS Directive, or Fuel EU Regulation?',
    a: `<p>Questions related to the EU MRV, EU ETS, or Fuel EU Maritime regulatory framework shall be addressed to the national Administering Authority through the MRV-TR support team:<br>${supportMail()}</p>` },
  { q: 'To whom can I address questions on MRV-TR system?',
    a: `<p>Questions related to MRV-TR shall be sent to the MRV-TR support team by using the following email address:<br>${supportMail()}</p>` },
  { q: 'Where can I get information about the XML interface?',
    a: `<p>The files below were updated on <b>29/11/2026</b> and contain the updated schemas for the bulk download and uploads.</p>
       <p>The content of the XML files and the controls processed during the upload are described ${pub('here', 'XML interface documentation')}.</p>
       <p>The XML Schemas and XML examples related to uploads can be found ${BULK_MATERIAL}.</p>
       <p>The XML Schema related to downloads can be found ${pub('here', 'XML download schema')}.</p>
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
// Kendi düğmeleriyle kaydedilen formlar Enter'da sayfayı göndermez. Satır içi onsubmit="return false" yerine
// (güvenlik politikası satır içi kodu engeller) tek bir dinleyici.
document.addEventListener('submit', e => { if (e.target.closest?.('form[data-nosubmit]')) e.preventDefault(); }, true);
// Centred modal dialog: dark title bar with a close ⊗, a body, and a footer of buttons.
const openModals = [];
document.addEventListener('keydown', e => {
  if (e.key === 'Escape') openModals.at(-1)?.close();
});
function modal(title, bodyHtml, footerHtml, { stacked = false, className = '' } = {}) {
  closeMenu();
  if (!stacked) openModals[0]?.close();
  const o = document.createElement('div');
  o.className = 'overlay';
  o.innerHTML = `<div class="modal" role="dialog" aria-modal="true" aria-label="${esc(title)}">
    <div class="modal-head"><span>${esc(title)}</span><button class="modal-x" aria-label="Close">⊗</button></div>
    <div class="modal-body">${bodyHtml}</div>
    <div class="modal-foot">${footerHtml}</div></div>`;
  if (className) o.firstElementChild.classList.add(...String(className).split(' ').filter(Boolean));
  document.body.appendChild(o);
  const dialog = { el: o, close };
  openModals.push(dialog);
  function close() {
    const index = openModals.indexOf(dialog);
    if (index >= 0) {
      closeMenu();
      openModals.splice(index).forEach(m => m.el.remove());
    }
  }
  o.addEventListener('click', e => { if (e.target === o) close(); });
  o.querySelector('.modal-x').onclick = close;
  return dialog;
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
        <span class="help" data-tip="Choose a file in the format that matches the selected data type (CSV, XLS, XML or ZIP). Monitoring Plans: XML file with up to 25 plans — sample file and codes in the FAQ.">?</span>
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
  $('#bulkValidate').onclick = async () => {
    const type = $('#bulkType').value;
    if (!type) return toast('Please select a data type.');
    if (!chosen) return toast('Please select a file to upload.');
    const regime = { 'MRV Monitoring Plans': 'Mrv', 'FEU Monitoring Plans': 'FuelEu' }[type];
    if (regime && CURRENT_ME) return mpXmlValidate(chosen, regime, $('#bulkValidate'), m);
    // B14: diğer veri türlerinin toplu yüklemesi henüz yok — dosya işlenmeden "hatasız" denmez, açıkça söylenir
    const w = modal('Upload data in bulk', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
      <p>Bulk upload of <b>${esc(type)}</b> is not supported yet. The file "${esc(chosen.name)}" has <b>not</b> been processed and no data was imported.</p>
      <p>Voyage and port emissions can be uploaded as CSV from the ship page (Voyage emissions / Port emissions › Upload file of voyage emissions).</p></div>`,
      '<button type="button" class="btn" id="bulkNsOk">Close</button>', { stacked: true, className: 'annual-fill-dialog' });
    $('#bulkNsOk', w.el).onclick = w.close;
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

// Listelerin ⟳ (refresh) butonu: kendi işleyicisi olmayan sayfa listelerinde sayfayı sunucudan yeniden yükler
document.addEventListener('click', e => {
  const b = e.target.closest('[data-pg="refresh"]');
  if (!b || b.onclick || b.closest('.overlay, .port-emissions, .annual-emissions') || !b.closest('#view')) return;
  if (CURRENT_ME) loadRealShips(CURRENT_ME).then(route); else route();
});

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
  m.className = anchor.closest('.overlay') ? 'menu menu-in-overlay' : 'menu';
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
    if (it.classList.contains('disabled')) return;     // pasif öğe hiçbir işlem başlatmaz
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
    m.innerHTML = [...(f.none ? ['All'] : ['All', 'None']), ...values].map(v => {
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
    const next = v === 'All' ? values : v === 'None' && !f.none ? [] : cur.includes(v) ? cur.filter(x => x !== v) : [...cur, v];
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
// Gerçek PDF (yazdırma penceresi değil): tablo, belge HTML'i ya da ekran bölümü
async function pdfRun(fn, ...args) {
  toast('Generating PDF…');
  try { await fn(...args); } catch (e) { toast((e && e.message) || 'The PDF could not be generated.'); }
}
const exportPdf = (cols, rows, name, title) => pdfRun(pdfTable, title || String(name).replace(/\.\w+$/, ''), cols.map(colText), rows.map(r => cols.map(c => colValue(c, r))), name);
const pagePdf = (el, title, filename) => pdfRun(pdfFromElement, el, { title, filename: filename || title });
const htmlPdf = (html, title, filename) => pdfRun(pdfFromHtml, html, { title, filename: filename || title });
function exportCsv(cols, rows, name) {
  const lines = [cols.map(colText), ...rows.map(r => cols.map(c => colValue(c, r)))]
    .map(l => l.map(v => `"${String(v).replace(/"/g, '""')}"`).join(','));
  download(name, new Blob(['﻿' + lines.join('\r\n')], { type: 'text/csv' }));
}
// A2: XLS bağlantıları gerçek Excel dosyası (.xlsx, Office Open XML) indirir — HTML tablo değil.
// Bağımlılıksız küçük yazıcı: sıkıştırmasız ZIP (STORE) + tek çalışma sayfası, metinler satır içi dize.
const CRC_TABLE = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(bytes) { let c = 0xFFFFFFFF; for (let i = 0; i < bytes.length; i++) c = CRC_TABLE[(c ^ bytes[i]) & 0xFF] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; }
function zipStore(files) {
  const enc = new TextEncoder(), parts = [], central = [];
  let offset = 0;
  const u16 = v => [v & 0xFF, (v >>> 8) & 0xFF], u32 = v => [v & 0xFF, (v >>> 8) & 0xFF, (v >>> 16) & 0xFF, (v >>> 24) & 0xFF];
  for (const [path, text] of files) {
    const name = enc.encode(path), data = enc.encode(text), crc = crc32(data);
    const common = [...u16(20), ...u16(0x0800), ...u16(0), ...u16(0), ...u16(0x21), ...u32(crc), ...u32(data.length), ...u32(data.length), ...u16(name.length), ...u16(0)];
    const local = new Uint8Array([...u32(0x04034b50), ...common, ...name]);
    parts.push(local, data);
    central.push(new Uint8Array([...u32(0x02014b50), ...u16(20), ...common, ...u16(0), ...u16(0), ...u16(0), ...u32(0), ...u32(offset), ...name]));
    offset += local.length + data.length;
  }
  const size = central.reduce((n, c) => n + c.length, 0);
  const end = new Uint8Array([...u32(0x06054b50), ...u16(0), ...u16(0), ...u16(files.length), ...u16(files.length), ...u32(size), ...u32(offset), ...u16(0)]);
  return new Blob([...parts, ...central, end], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
}
function exportXls(cols, rows, name) {
  const x = v => String(v ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F]/g, '');
  const ref = (c, r) => { let s = ''; for (let n = c + 1; n > 0; n = Math.floor((n - 1) / 26)) s = String.fromCharCode(65 + ((n - 1) % 26)) + s; return s + (r + 1); };
  const cell = (v, c, r, style = '') => typeof v === 'number' && Number.isFinite(v)
    ? `<c r="${ref(c, r)}"${style}><v>${v}</v></c>`
    : `<c r="${ref(c, r)}" t="inlineStr"${style}><is><t xml:space="preserve">${x(v)}</t></is></c>`;
  const data = [cols.map(colText), ...rows.map(r => cols.map(c => colValue(c, r)))];
  const sheet = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>${
    data.map((row, r) => `<row r="${r + 1}">${row.map((v, c) => cell(v, c, r, r === 0 ? ' s="1"' : '')).join('')}</row>`).join('')}</sheetData></worksheet>`;
  const files = [
    ['[Content_Types].xml', '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>'],
    ['_rels/.rels', '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>'],
    ['xl/workbook.xml', '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Sheet1" sheetId="1" r:id="rId1"/></sheets></workbook>'],
    ['xl/_rels/workbook.xml.rels', '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>'],
    ['xl/styles.xml', '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>'],
    ['xl/worksheets/sheet1.xml', sheet],
  ];
  download(String(name).replace(/\.xls$/i, '.xlsx'), zipStore(files));
}

// H74: kendi işleyicisi olmayan PDF / XLS / CSV bağlantıları, üstlerindeki tabloyu dışa aktarır (tıklanınca boşa gitmez)
document.addEventListener('click', e => {
  const a = e.target.closest('a.exp');
  if (!a || Object.keys(a.dataset).length || a.onclick) return;
  const host = a.closest('.pager')?.parentElement;
  const tables = host ? [...host.querySelectorAll('table')].filter(t => !a.closest('.pager').contains(t)) : [];
  const table = tables[tables.length - 1];
  const type = originalText(a).trim().toLowerCase();
  if (!table) { toast('There is no data to export.'); return; }
  if (type === 'pdf') { pagePdf(table, document.querySelector('#view h2, #view .wsec-title, .overlay:last-of-type .modal h3')?.textContent?.trim() || 'MRV-TR export', 'export'); return; }
  const head = [...table.querySelectorAll('thead tr:last-child th')].map(th => th.innerText.trim());
  const body = [...table.querySelectorAll('tbody tr')].filter(tr => !/No records found/i.test(tr.innerText))
    .map(tr => [...tr.children].map(td => td.innerText.trim()));
  const width = Math.max(head.length, ...body.map(r => r.length));
  const cols = Array.from({ length: width }, (_, k) => ({ key: String(k), label: head[k] ?? '' }));
  const rows = body.map(r => Object.fromEntries(r.map((v, k) => [String(k), v])));
  const name = ((document.querySelector('body > .overlay:last-of-type .modal-head span')?.textContent || location.hash.split('/').pop() || 'export')
    .replace(/[^\w-]+/g, '-').toLowerCase()) + (type === 'xls' ? '.xls' : '.csv');
  if (type === 'xls') exportXls(cols, rows, name); else exportCsv(cols, rows, name);
});

/* ===================== Message boards ===================== */
const SEVERITIES = [['all', 'All'], ['info', 'Info'], ['warn', 'Warning'], ['err', 'Error']];
const ICONS = {
  info: '<svg viewBox="0 0 16 16"><path d="M8 7v6M8 3.5v.5"/></svg>',
  warn: '<svg viewBox="0 0 16 16"><path d="M8 2L1.5 14h13zM8 6.5v3.5M8 12v.2"/></svg>',
  err: '<svg viewBox="0 0 16 16"><circle cx="8" cy="8" r="6"/><path d="M3.8 12.2l8.4-8.4"/></svg>',
};
const mbState = { open: false, filter: 'all' };

// H19 / H67: oturum açmış kullanıcıda pano sunucudaki mesajları gösterir (sistem olayları + yönetici duyuruları);
// oturumsuz prototip ekranlarında eski örnek mesajlar kalır.
const BOARD = { active: [], history: [], at: 0, loading: null };
const LEVEL_SEV = { Info: 'info', Warning: 'warn', Error: 'err' };
const SEV_TEXT = { info: 'Info', warn: 'Warning', err: 'Error' };
const boardMessages = pid => CURRENT_ME
  ? BOARD.active.map(m => ({ id: m.id, sev: LEVEL_SEV[m.level] || 'info', text: m.text, link: m.link, at: m.createdAt }))
  : (MESSAGES[pid] || []);
function messageBoardHtml(pid) {
  const msgs = boardMessages(pid);
  const count = s => msgs.filter(m => s === 'all' || m.sev === s).length;
  const shown = msgs.filter(m => mbState.filter === 'all' || m.sev === mbState.filter);
  const stamp = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
  return `
  <section class="mb${mbState.open ? ' open' : ''}" data-pid="${esc(pid)}">
    <div class="mb-head">
      <button class="mb-toggle" id="mbToggle" aria-label="Show or hide messages" aria-expanded="${mbState.open}"><span class="chev"></span></button>
      <span class="mb-title" id="mbTitle">Message Boards</span>
      ${SEVERITIES.map(([s, l]) => `<button class="mb-pill ${s}${mbState.filter === s ? ' on' : ''}" data-sev="${s}">${ICONS[s] || ''}${l}<span class="cnt">${count(s)}</span></button>`).join('')}
      <span class="mb-tools">
        <button class="btn" id="alertHistory">Alert history</button>
        ${msgs.length ? '<button class="btn" id="dismissSel">Dismiss selected</button>' : ''}
      </span>
    </div>
    <div class="mb-body">${shown.map(m => `
      <div class="mb-row ${m.sev}">
        <input type="checkbox" class="mb-chk" data-id="${esc(m.id)}" aria-label="Select message">${ICONS[m.sev]}
        <span class="mb-text">${m.at ? `<span class="mb-at">${esc(stamp(m.at))}</span> ` : ''}${esc(m.text)}${m.link ? ` <a class="mb-link" href="${esc(m.link)}">Open page</a>` : ''}</span>
        <button class="mb-x" data-id="${esc(m.id)}" aria-label="Dismiss">×</button>
      </div>`).join('') || '<div class="mb-empty">No messages.</div>'}
    </div>
  </section>`;
}
// panoyu sayfayı yeniden çizmeden yerinde güncelle
function redrawBoard() {
  const sec = document.querySelector('#view section.mb'); if (!sec) return;
  const pid = sec.dataset.pid;
  sec.outerHTML = messageBoardHtml(pid);
  bindMessageBoard(pid, false);
}
async function refreshBoard(force = false) {
  if (!CURRENT_ME) return;
  if (!force && BOARD.at && Date.now() - BOARD.at < 15000) return;
  BOARD.loading ||= api.messages()
    .then(r => { BOARD.active = r.active || []; BOARD.history = r.history || []; BOARD.at = Date.now(); })
    .catch(() => {}).finally(() => { BOARD.loading = null; });
  await BOARD.loading;
  redrawBoard();
}
// Alert history: kapatılanlar dahil mesaj geçmişi; My Fleet'te gemi uyarıları (ör. eksik zorunlu gemi bilgisi) da
async function openAlertHistory(pid) {
  if (CURRENT_ME) await refreshBoard(true);
  const hist = CURRENT_ME ? BOARD.history : (MESSAGES[pid] || []).map(m => ({ level: SEV_TEXT[m.sev], text: m.text }));
  const stamp = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
  const ships = pid === 'myfleet' ? SHIPS.filter(s => s.alert) : [];
  const w = modal('Alert history', `<table class="grid cfg-grid"><thead><tr><th>Date</th><th>Type</th><th>Message</th><th>Dismissed</th></tr></thead>
      <tbody>${hist.length ? hist.map(m => `<tr><td>${esc(stamp(m.createdAt))}</td><td>${esc(m.level || '')}</td><td>${esc(m.text)}${m.link
        ? ` <a href="${esc(m.link)}" data-ah-link>Open page</a>` : ''}</td><td>${esc(stamp(m.dismissedAt))}</td></tr>`).join('') : '<tr><td colspan="4">No records found!</td></tr>'}</tbody></table>
    ${ships.length ? `<h4 class="feu-icb-title">Ship alerts</h4><table class="grid cfg-grid"><thead><tr><th>IMO</th><th>Name</th><th>Alert</th></tr></thead>
      <tbody>${ships.map(s => `<tr><td>${esc(s.imo)}</td><td>${esc(s.name)}</td><td>${esc(s.alert)}</td></tr>`).join('')}</tbody></table>` : ''}`,
    '<button type="button" class="btn" id="ahClose">Close</button>', { className: 'cfg-dialog' });
  $('#ahClose', w.el).onclick = w.close;
  w.el.querySelectorAll('[data-ah-link]').forEach(a => a.addEventListener('click', () => w.close()));
}
function bindMessageBoard(pid, load = true) {
  const toggle = () => { mbState.open = !mbState.open; redrawBoard(); };
  const head = document.querySelector('#view section.mb'); if (!head) return;
  $('#mbToggle', head).onclick = toggle;
  $('#mbTitle', head).onclick = toggle;
  head.querySelectorAll('.mb-pill').forEach(p => p.onclick = () => { mbState.filter = p.dataset.sev; mbState.open = true; redrawBoard(); });
  $('#alertHistory', head).onclick = () => openAlertHistory(pid);
  const dismiss = async ids => {
    if (CURRENT_ME) {
      try { await api.dismissMessages(ids); } catch (e) { toast((e && e.message) || 'The messages could not be dismissed.'); return; }
      BOARD.active = BOARD.active.filter(m => !ids.includes(m.id));
      refreshBoard(true);
    } else { MESSAGES[pid] = (MESSAGES[pid] || []).filter(m => !ids.includes(String(m.id))); redrawBoard(); }
    toast(ids.length === 1 ? 'Message dismissed.' : `${ids.length} messages dismissed.`);
  };
  $('#dismissSel', head)?.addEventListener('click', () => {
    const ids = [...head.querySelectorAll('.mb-chk:checked')].map(c => c.dataset.id);
    if (ids.length) return dismiss(ids);
    mbState.open = true; redrawBoard();
    toast('Tick the messages you want to dismiss.');
  });
  head.querySelectorAll('.mb-x').forEach(b => b.onclick = () => dismiss([b.dataset.id]));
  if (load) refreshBoard();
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

// My Fleet MP Status filtresi: "MRV: Draft" / "FEU: Draft" / "MRV/FEU: Draft" satırlarından rejime göre durum
const MP_FLEET_STATUSES = ['Draft', 'Submitted to Verifier', 'Assessed', 'Under Revision', 'Outdated'];
const mpStatusOf = (r, code) => {
  for (const line of String(r.mp || '').split('\n')) {
    const [scope, ...rest] = line.split(': ');
    if (scope.split('/').includes(code)) return rest.join(': ');
  }
  return '';
};

// THETIS v10.2 My Fleet: Verifier "MRV: … / FEU: …", Company "MRV/FEU: …" (rapor satırında yalnız o rejim)
// (THETIS 7.0.1 videosu: kapsamlar farklı şirketlerde olabilir; aynıysa "MRV/FEU: …" tek satır)
const fleetFeuVerifier = r => (r._assignments || []).find(a => a.regime === 'FuelEu')?.verifierName || r._feuVerifier || '';
const fleetMrvVerifier = r => (r._assignments || []).find(a => a.regime === 'Mrv')?.verifierName || '';
const fleetScopeCo = (r, sc) => (r._scopeCompanies || []).find(x => x.scope === sc)?.company || '';
const fleetPair = (m, f) => m && f && m === f ? `MRV/FEU: ${m}` : [m && `MRV: ${m}`, f && `FEU: ${f}`].filter(Boolean).join('\n');
const fleetVerifierText = r => {
  const f = fleetFeuVerifier(r), m = fleetMrvVerifier(r) || (r._assignments?.length ? '' : r.verifier || '');
  if (r._feu) return f ? `FEU: ${f}` : '';
  if (r._er) return m ? `MRV: ${m}` : '';
  return fleetPair(m, f);
};
const fleetCompanyText = r => {
  const has = (r._scopeCompanies || []).length;
  const m = has ? fleetScopeCo(r, 'MrvEts') : r.companyName || '', f = has ? fleetScopeCo(r, 'FuelEu') : '';
  if (r._feu) return (f || r.companyName) ? `FEU: ${f || r.companyName}` : '';
  if (r._er) return (m || r.companyName) ? `MRV: ${m || r.companyName}` : '';
  return fleetPair(m, f);
};
const fleetHasScope = (r, sc) => !r._imo || (r._scopes || ['MrvEts', 'FuelEu']).includes(sc);
const fleetGt = r => { const g = r.gt ?? (r._imo ? shipParticulars(r).ship.gt : ''); return g === '' || g == null || isNaN(+g) ? null : +g; };

const flagVrStatus = r => !r.erStatus ? '' : ['Dogrulandi', 'IdareyeSunuldu', 'IdariKararVerildi'].includes(r.erStatus) ? 'Satisfactory'
  : r.erStatus === 'OlumsuzSonuclandi' ? 'Not satisfactory' : '';
const LIST_PAGES = {
  myfleet: {
    data: fleetRows,
    sort: { col: 'period', dir: -1 },
    selected: -1,
    // THETIS v10.2 My Fleet filtre düzeni (5 sütun)
    filters: [
      [fText('imo', 'IMO Number', imoMatch), fSelect('type', 'Ship type', () => SHIP_TYPES, eq('type')),
       // H25: gerçek gemide şirket kapsam sahiplerinden (_scopeCompanies) gelir
       fSelect('company', 'Company', () => uniq(SHIPS.flatMap(s => [s.companyName, ...(s._scopeCompanies || []).map(x => x.company)]).filter(Boolean)),
         (r, v) => r.companyName === v || (r._scopeCompanies || []).some(x => x.company === v)),
       fSelect('alert', 'Alert', () => ['Yes', 'No'], (r, v) => (v === 'Yes') === Boolean(r.alert))],
      [fSelect('name', 'Ship Name', () => uniq(SHIPS.map(s => s.name)), eq('name')), fSelect('flag', 'Flag', () => uniq(SHIPS.map(s => s.flag)), eq('flag')),
       // H60: seçenekler tek tek doğrulayıcı adlarıdır (MRV + FEU birleşik metni ayrı seçenek olmaz)
       fSelect('verifier', 'Verifier', () => uniq(SHIPS.flatMap(s => [...String(s.verifier || '').split(', '), fleetFeuVerifier(s)]).filter(Boolean)),
         (r, v) => String(r.verifier || '').split(', ').includes(v) || fleetFeuVerifier(r) === v),
       fSelect('inFleet', 'In Fleet', () => ['Both', 'Yes', 'No'], (r, v) => v === 'Both' || r.inFleet === (v === 'Yes'), 'Yes')],
      [fSelect('er', 'MRV ER Status', () => ER_STATUSES, (r, v) => String(r.er || '').toLowerCase() === v.toLowerCase()),
       fSelect('vr', 'MRV VR Status', () => VR_STATUSES, prefixed('vr')),
       fSelect('mp', 'MRV MP Status', () => MP_FLEET_STATUSES, (r, v) => mpStatusOf(r, 'MRV') === v),
       fRange('gt', 'Gross Tonnage', (r, v) => { const g = fleetGt(r); return g != null && (v.from === '' || v.from == null || g >= +v.from) && (v.to === '' || v.to == null || g <= +v.to); })],
      [fSelect('feuRp', 'FEU RP Status', () => ER_STATUSES, (r, v) => Boolean(r._feu) && erDetailStatus(r._feu.status).toLowerCase() === v.toLowerCase()),
       fSelect('feuVr', 'FEU VR Status', () => VR_STATUSES, (r, v) => r.vr === 'FEU: ' + v),
       fSelect('feuMp', 'FEU MP Status', () => MP_FLEET_STATUSES, (r, v) => mpStatusOf(r, 'FEU') === v)],
      [{ ...fMulti('period', 'Reporting Period', () => ['None', ...PERIODS], (r, v) => v.includes(String(r.period || 'None'))), none: true },
       fSelect('doc', 'DoC Status', () => DOC_STATUSES, eq('doc')), fSelect('scope', 'Legal scope', () => SCOPES, (r, v) => r._imo   // H16: gerçek gemide kapsam _scopes (MrvEts / FuelEu)
         ? fleetHasScope(r, v === 'FuelEU' ? 'FuelEu' : 'MrvEts') : String(r.scope || '').split(', ').includes(v))],
    ],
    cols: [
      { key: 'imo', label: 'IMO' },
      { key: 'name', label: 'Name', tip: true, wide: true },
      { key: 'flag', label: 'Flag', html: r => flag(r.flag) },
      { key: 'type', label: 'Ship Type', tip: true },
      { key: 'mp', label: 'MP Status', wide: true, html: r => esc(r.mp).split('\n').join('<br>'), value: r => r.mp },
      { key: 'report', label: 'Report Status', tip: true, wide: true },
      { key: 'vr', label: 'VR Status', tip: true },
      { key: 'period', label: 'Reporting Period', html: r => r.period ? r.period + (r.periodNote ? `<br>(${esc(r.periodNote)})` : '') : '',
        value: r => r.period ? r.period + (r.periodNote ? ` (${r.periodNote})` : '') : '' },
      { key: 'verifier', label: 'Verifier', html: r => esc(fleetVerifierText(r)).split('\n').join('<br>'), value: fleetVerifierText, sortBy: fleetVerifierText },
      { key: 'companyName', label: 'Company', tip: true, wide: true, html: r => esc(fleetCompanyText(r)).split('\n').join('<br>'), value: fleetCompanyText, sortBy: fleetCompanyText },
    ],
    actions: openShipActions,
    // doğrulayıcı filosu şirketlerce kurulur → Add Ship / toplu veri yok
    footer: () => CURRENT_ME?.workspace === 'Dogrulayici' ? '' : `
      <div class="pagebtns">
        <button class="btn" id="addShip"${addShipBlocked() ? ' disabled' : ''}>Add Ship</button>
        <span><button class="btn" id="bulkDl">Download data in bulk</button><button class="btn" id="bulkUl">Upload data in bulk</button></span>
      </div>`,
    bindFooter: (P, rows) => {
      if (!$('#addShip')) return;
      $('#addShip').onclick = openAddShip;
      $('#bulkDl').onclick = () => exportCsv(P.cols, rows, 'myfleet.csv');
      $('#bulkUl').onclick = openBulkUpload;
    },
  },
  mycompanies: {
    data: () => mcRows(),
    flatSearch: true,
    sort: { col: 'period', dir: -1 },
    selected: 0,
    filters: [
      [fText('imo', 'IMO Number', imoMatch), fSelect('alert', 'Alert', () => ['Yes', 'No'], (r, v) => (v === 'Yes') === Boolean(r.alert))],   // H22
      [fSelect('company', 'Company', () => uniq(mcRows().map(r => r.company)), eq('company')), fSelect('country', 'Country', () => uniq(mcRows().map(r => r.country)), eq('country'))],
      [fSelect('cer', 'CER Status', () => uniq(mcRows().map(r => r.cer)), eq('cer')), fSelect('cvr', 'CVR Status', () => uniq(mcRows().map(r => r.cvr)), eq('cvr'))],
      [fSelect('verifier', 'Verifier', () => uniq(mcRows().map(r => r.verifier)), eq('verifier')),
       fSelect('period', 'Reporting Period', () => uniq(mcRows().map(r => r.period)).reverse(), eq('period'))],
      [fSelect('ms', 'Attributed to MS', () => uniq(mcRows().map(r => r.ms)), eq('ms'))],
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
    actions: (btn, r) => r._verifierRow ? openVerifierCompanyActions(btn, r) : r._companyRow ? openRealCompanyActions(btn, r) : openCompanyActions(btn, r),
  },
  // THETIS F02 "Flag State user first login": bayrağı taşıyan gemiler (filoyu şirketler kurar)
  flagfleet: {
    data: () => SHIPS,
    sort: { col: 'period', dir: -1 },
    selected: -1,
    filters: [
      [fText('imo', 'IMO Number', imoMatch), fSelect('type', 'Ship type', () => SHIP_TYPES, eq('type')),
       fSelect('alert', 'Alert', () => ['Yes', 'No'], (r, v) => (v === 'Yes') === Boolean(r.alert))],
      [fSelect('name', 'Ship Name', () => uniq(SHIPS.map(s => s.name)), eq('name')), fSelect('flag', 'Flag', () => uniq(SHIPS.map(s => s.flag)), eq('flag')),
       fSelect('inFleet', 'In Fleet', () => ['Both', 'Yes', 'No'], (r, v) => v === 'Both' || r.inFleet === (v === 'Yes'), 'Yes')],
      [fSelect('company', 'Company', () => uniq(SHIPS.map(s => s.companyName).filter(Boolean)), eq('companyName')),
       fSelect('verifier', 'Verifier', () => uniq(SHIPS.map(s => s.verifier).filter(Boolean)), eq('verifier'))],
      [fSelect('period', 'Reporting Period', () => uniq(SHIPS.map(s => s.period).filter(Boolean)).sort().reverse(), eq('period')),
       fSelect('er', 'ER Status', () => ER_STATUSES, (r, v) => erDetailStatus(r.erStatus) === v)],
      [fSelect('vr', 'VR Status', () => VR_STATUSES, (r, v) => flagVrStatus(r) === v),
       fSelect('doc', 'DoC Status', () => DOC_STATUSES, (r, v) => (flagVrStatus(r) === 'Satisfactory' ? 'Issued' : 'Not issued') === v)],
    ],
    cols: [
      { key: 'imo', label: 'IMO' },
      { key: 'alert', label: 'Alert', html: r => `<span class="fs-alert" data-tip="${esc(r.alert || 'No alerts')}">i</span>`, value: r => r.alert || '' },
      { key: 'name', label: 'Name', tip: true },
      { key: 'flag', label: 'Flag', html: r => flag(r.flag) },
      { key: 'type', label: 'Ship Type', tip: true },
      { key: 'erStatus', label: 'ER Status', tip: true, html: r => esc(erDetailStatus(r.erStatus)), value: r => erDetailStatus(r.erStatus) },
      { key: 'vrStatus', label: 'VR Status', html: r => esc(flagVrStatus(r)), value: flagVrStatus },
      { key: 'period', label: 'Reporting Period' },
      { key: 'verifier', label: 'Verifier', tip: true },
      { key: 'companyName', label: 'Company', tip: true },
    ],
    // B20: doğrulanmış rapor ve VR / DoC bayrak devletince açılır (Verification Report revision sekmesinden indirilir)
    actions: (btn, s) => popup(btn, `<div class="item" data-go="view">Ship <span>›</span></div>${s._flagReportId
        ? `<div class="item">MRV Emission Report <span>›</span><div class="menu sub"><div class="item" data-go="er-view">View</div></div></div>
           <div class="item">Verification Report / DoC <span>›</span><div class="menu sub"><div class="item" data-go="vr-view">View</div></div></div>`
        : '<div class="item disabled" aria-disabled="true">MRV Emission Report</div>'}`, go => {
      if (go === 'er-view') { location.hash = erDetailPath(s._flagReportId); return; }
      if (go === 'vr-view') { location.hash = erDetailPath(s._flagReportId, 'verification-revision'); return; }
      if (go !== 'view') return;
      const w = modal('Ship', `<div class="cfg-summary">${field('IMO', s.imo)}${field('Name', s.name)}${fieldHtml('Flag', flag(s.flag))}
        ${field('Ship type', s.type)}${field('Company', s.companyName)}${field('Verifier', s.verifier)}</div>`,
        '<button type="button" class="btn" id="fsClose">Close</button>', { className: 'cfg-dialog' });
      $('#fsClose', w.el).onclick = w.close;
    }),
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
      // H5: ayrıntı seçenekleri gerçekten bir pencere açar (yalnız bildirim balonu değil)
      go => {
        const pairs = go === 'ship'
          ? [['IMO', r.imo], ['Name', r.name], ['Ship type', r.type], ['Company', r.company]]
          : [['Ship', `${r.name} (IMO ${r.imo})`], ['Reporting period', r.period], ['Report coverage', r.coverage || 'Full Reporting Period'],
             ['Total CO₂ emissions [m tonnes]', r.co2], ['Total CO₂eq emissions [m tonnes]', r.co2eq]];
        const w = modal(go === 'ship' ? 'Ship details' : 'Emission report details',
          `<div class="cfg-summary">${pairs.map(([k, v]) => field(k, v ?? '')).join('')}</div>`,
          '<button type="button" class="btn" id="pubDetClose">Close</button>', { className: 'cfg-dialog' });
        $('#pubDetClose', w.el).onclick = w.close;
      }),
  },
};

const filterDefaults = P => Object.fromEntries(P.filters.flat().filter(f => f.def != null).map(f => [f.id, f.def]));
const state = { role: 'company', lists: {}, pageSize: 10, tab: 'company', editingVerifier: false, mpEdit: null, mpSub: null, faqOpen: 0, verifier: { year: '2026', eua: 86 }, calc: null, quality: null };
for (const [pid, P] of Object.entries(LIST_PAGES))
  state.lists[pid] = { filters: filterDefaults(P), applied: filterDefaults(P), sort: { ...P.sort }, page: 1, selected: P.selected };

function listRows(P, S) {
  let rows = P.data().filter(r => P.filters.flat().every(f => isEmpty(S.applied[f.id]) || f.match(r, S.applied[f.id])));
  const { col, dir } = S.sort;
  // A6: sütun ekranda gösterilen değere göre sıralanır (ör. "MRV: …" doğrulayıcı / şirket metni); metinler alfabetik
  const colDef = (P.cols || []).find(c => c.key === col);
  const val = r => colDef?.sortBy ? colDef.sortBy(r) : r[col];
  if (col) rows = [...rows].sort((a, b) => {
    const x = val(a), y = val(b);
    if (x == null || x === '') return 1;
    if (y == null || y === '') return -1;
    if (typeof x === 'number' && typeof y === 'number') return (x - y) * dir;
    return String(x).localeCompare(String(y), 'en', { numeric: true, sensitivity: 'base' }) * dir;
  });
  return rows;
}

// H18: kayıtlı filtreler (tarayıcıda, liste başına); çoklu seçimler (Set) JSON için diziye çevrilir
const SAVED_FILTERS_KEY = pid => `mrvFilters:${pid}`;
const filtersToJson = f => JSON.stringify(f, (k, v) => v instanceof Set ? { __set: [...v] } : v);
const filtersFromJson = t => JSON.parse(t, (k, v) => v && typeof v === 'object' && Array.isArray(v.__set) ? new Set(v.__set) : v);
function readSavedFilters(pid) {
  try { return (JSON.parse(localStorage.getItem(SAVED_FILTERS_KEY(pid)) || '[]') || []).filter(x => x && x.name && x.filters); } catch (e) { return []; }
}
function writeSavedFilters(pid, list) {
  try { localStorage.setItem(SAVED_FILTERS_KEY(pid), JSON.stringify(list)); return true; } catch (e) { return false; }
}
function openSavedFilters(anchor, pid, P, S) {
  const saved = readSavedFilters(pid);
  const html = (saved.length ? saved.map((x, i) => `<div class="item" data-go="load:${i}">${esc(x.name)}</div>`).join('')
      : '<div class="item disabled" aria-disabled="true">No saved filters</div>')
    + '<div class="item" data-go="save">Save current filter…</div>'
    + `<div class="item${saved.length ? '' : ' disabled'}"${saved.length ? '' : ' aria-disabled="true"'} data-go="clear">Delete saved filters</div>`;
  popup(anchor, html, go => {
    if (go.startsWith('load:')) {
      const x = saved[+go.slice(5)];
      try { S.filters = { ...filterDefaults(P), ...filtersFromJson(x.filters) }; } catch (e) { toast('The saved filter could not be read.'); return; }
      S.applied = structuredClone(S.filters); S.page = 1; renderListPage(pid); toast(`Filter "${x.name}" applied`);
    } else if (go === 'save') {
      const m = modal('Save filter', `<div class="form-row"><label for="sfName">Filter name *</label><div class="fr-field"><input id="sfName" maxlength="60"></div></div>
        <p class="er-create-error" id="sfErr" role="alert" hidden></p>`,
        '<button type="button" class="btn dark" id="sfOk">Save</button><button type="button" class="btn" id="sfCancel">Cancel</button>');
      const input = $('#sfName', m.el); input.focus();
      $('#sfCancel', m.el).onclick = m.close;
      const ok = () => {
        const name = input.value.trim(), err = $('#sfErr', m.el);
        if (!name) { err.textContent = 'Please enter a filter name.'; err.hidden = false; return; }
        const list = readSavedFilters(pid).filter(x => x.name !== name);
        list.push({ name, filters: filtersToJson(S.filters) });
        if (!writeSavedFilters(pid, list)) { err.textContent = 'The filter could not be saved in this browser.'; err.hidden = false; return; }
        m.close(); toast(`Filter "${name}" saved`);
      };
      $('#sfOk', m.el).onclick = ok;
      input.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); ok(); } };
    } else if (go === 'clear') {
      writeSavedFilters(pid, []); toast('Saved filters deleted');
    }
  });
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
  // şirketin FİLOM'u: Liste | Harita sekmeleri — harita sekmesi ayrı görünüm
  if (pid === 'myfleet' && MAPS_VIEW === 'map' && CURRENT_ME?.workspace === 'Sirket') { renderFleetMapView(); return; }
  const P = LIST_PAGES[pid], S = state.lists[pid];
  const all = listRows(P, S);
  const pages = Math.max(1, Math.ceil(all.length / state.pageSize));
  S.page = Math.min(S.page, pages);
  const from = (S.page - 1) * state.pageSize;
  const rows = all.slice(from, from + state.pageSize);

  $('#view').innerHTML = `
  ${P.public || (pid === 'flagfleet' && !CURRENT_ME) ? '' : messageBoardHtml(pid)}${pid === 'myfleet' ? cfgPartnerBand() : ''}
  <section class="search${P.flatSearch ? ' flat' : ''}${pid === 'flagfleet' ? ' five' : ''}">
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
      <thead><tr><th class="nosort">${pid === 'myfleet' ? fleetViewIcon('map') : ''}</th>${P.cols.map(c => `<th data-col="${c.key}">${c.label}${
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
  if (pid === 'myfleet') bindFleetViewTabs();

  if (!P.public && (pid !== 'flagfleet' || CURRENT_ME)) bindMessageBoard(pid);
  if (pid === 'myfleet') fillPartnerBand();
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
  // H18: Filter ▾ ayrı bir iş görür — kayıtlı filtreler (THETIS): mevcut filtreyi kaydet, kayıtlıyı uygula, kayıtlıları sil
  $('#doFilter').onclick = e => { e.stopPropagation(); readFilters(); openSavedFilters(e.currentTarget, pid, P, S); };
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
  view.querySelectorAll('tbody tr[data-key]').forEach(tr => tr.onclick = () => { S.selected = isNaN(+tr.dataset.key) ? tr.dataset.key : +tr.dataset.key; rerender(); });
  view.querySelectorAll('.actbtn').forEach(b => b.onclick = e => {
    e.stopPropagation();
    // satır anahtarı sayı (prototip) ya da metin ("vc0", "cc0-1") olabilir
    const k = isNaN(+b.dataset.act) ? b.dataset.act : +b.dataset.act;
    S.selected = k;
    view.querySelectorAll('tbody tr').forEach(tr => tr.classList.toggle('sel', tr.dataset.key === String(k)));
    P.actions(b, P.data().find(r => String(r.key) === String(k)) ?? P.data()[k]);
  });
  view.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => {
    const p = { first: 1, prev: S.page - 1, next: S.page + 1, last: pages, refresh: S.page }[b.dataset.pg];
    S.page = Math.max(1, Math.min(pages, p)); rerender();
  });
  $('#pgInput').onchange = e => { S.page = Math.max(1, Math.min(pages, +e.target.value || 1)); rerender(); };
  view.querySelectorAll('[data-export]').forEach(a => a.onclick = () => {
    const type = a.dataset.export;
    if (type === 'pdf') exportPdf(P.cols, all, `${pid}.pdf`, P.title || { myfleet: 'My Fleet', mycompanies: 'My Companies', flagfleet: 'My Fleet', emissionReport: 'CO2 Emission Report', 'emission-report': 'CO2 Emission Report' }[pid] || pid);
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
// Doğrulayıcı My Fleet: atandığı kapsamın izleme planı / raporu görüntülenir (değerlendirme ve doğrulama o sayfalarda)
// My Fleet › Download › Verification Report vN / DoC (THETIS): satırın raporunun son VR sürümü
async function fleetDownloadVr(s, doc) {
  try {
    const info = await api.verificationReports(s._er.id);
    const v = (info.versions || [])[0];
    if (!v || (doc && (!v.docStatus || v.docStatus === 'Invalid'))) { toast(doc ? 'No DoC is available for this report.' : 'No verification report is available.'); return; }
    vrPrint(info, v, doc ? 'doc' : 'vr');
  } catch (e) { toast((e && e.message) || 'The document could not be downloaded.'); }
}
// Doğrulayıcı › My Companies: atandığı gemilerin şirketleri (kapsam bazında şirket), gemi / rapor sayıları
function verifierCompanyRows() {
  const by = new Map();
  for (const sh of SHIPS) for (const sc of sh._scopeCompanies || []) {
    const r = by.get(sc.company) || { company: sc.company, ships: new Set(), ers: new Set(), periods: [] };
    r.ships.add(sh._imo);
    for (const e of [...(sh._ers || []), ...(sh._feus || [])]) { r.ers.add(e.id); r.periods.push(+e.period); }
    by.set(sc.company, r);
  }
  return [...by.values()].map((r, i) => ({ key: 'vc' + i, _verifierRow: true, imo: '', alert: '', company: r.company, country: '',
    ships: r.ships.size, shipsErs: r.ers.size, cer: '', cvr: '', period: r.periods.length ? Math.max(...r.periods) : '', co2: '',
    verifier: CURRENT_ME?.organizationName || '', ms: '' }));
}
// My Companies kaynağı: doğrulayıcı → atandığı şirketler; şirket → kendi şirketleri (gerçek gemiler + raporlar); giriş yoksa prototip
const mcRows = () => !CURRENT_ME ? ROWS : CURRENT_ME.workspace === 'Dogrulayici' ? verifierCompanyRows() : companyCompanyRows();
// Şirket › My Companies: Config'teki şirketler (yoksa kurum) × raporlama dönemi; gemi / rapor sayıları ve CO2eq gerçek MRV raporlarından
function companyCompanyRows() {
  const configured = cfgCompanies();
  const list = configured.length ? configured.map(c => ({ name: c.name, number: c.number || '', country: c.country || '' }))
    : [{ name: CURRENT_ME?.organizationName || '', number: '', country: CURRENT_ME?.country || '' }];
  const rows = [];
  list.forEach((c, ci) => {
    const ships = SHIPS.filter(sh => sh.inFleet !== false && (sh._scopeCompanies || []).some(x => x.mine && x.scope === 'MrvEts' && (x.company === c.name || !configured.length)));
    const byPeriod = new Map();
    for (const sh of ships) for (const e of sh._ers || []) {
      const g = byPeriod.get(+e.period) || { ers: 0, co2: 0, vers: new Set(), ships: new Set() };
      g.ers++; g.co2 += +e.total || 0; g.ships.add(sh._imo);
      fleetMrvVerifier(sh) && g.vers.add(fleetMrvVerifier(sh));
      byPeriod.set(+e.period, g);
    }
    const ms = EU_MEMBER_STATES.includes(c.country) ? c.country : '';
    const base = { _companyRow: true, imo: c.number, alert: '', company: c.name, country: c.country, cer: '', cvr: '', ms, _company: c };
    [...byPeriod.entries()].sort((a, b) => b[0] - a[0]).forEach(([p, g], i) => rows.push({ ...base, key: `cc${ci}-${i}`, ships: g.ships.size,
      shipsErs: g.ers, period: p, co2: Math.round(g.co2), verifier: [...g.vers].join(', ') }));
    rows.push({ ...base, key: `cc${ci}`, ships: ships.length, shipsErs: null, period: null, co2: null,
      verifier: uniq(ships.map(fleetMrvVerifier).filter(Boolean)).join(', ') });
  });
  return rows;
}
function openRealCompanyActions(btn, r) {
  popup(btn, `<div class="item">Company <span>›</span><div class="menu sub"><div class="item" data-go="edit">Edit</div>
      <div class="item" data-go="ships">Ships</div><div class="item" data-go="shipsers">Ships ERs</div></div></div>
    <div class="item disabled" aria-disabled="true">Company Emission Report</div>
    <div class="item" data-go="download">Download</div>`, go => {
    if (go === 'edit') { state.cfgTab = 'companies'; state.cfgEditCompany = r.company || r.name || r.imo; location.hash = '#private/config'; }
    else if (go === 'download') exportCsv(LIST_PAGES.mycompanies.cols, [r], `${r.imo || 'company'}-${r.period ?? 'all'}.csv`);
    else {
      // My Fleet bu şirket (ve ER satırında dönem) ile süzülür
      const S = state.lists.myfleet;
      S.filters = { ...S.filters, company: r.company }; S.applied = { ...S.applied, company: r.company };
      // H21: Ships ERs yalnız rapor satırlarını gösterir (satırın dönemi ya da raporu olan tüm dönemler)
      if (go === 'shipsers') {
        const periods = r.period ? [String(r.period)] : PERIODS.map(String);
        S.filters.period = periods; S.applied.period = [...periods];
      } else { S.filters.period = filterDefaults(LIST_PAGES.myfleet).period; S.applied.period = filterDefaults(LIST_PAGES.myfleet).period; }
      S.page = 1;
      location.hash = '#private/myfleet';
    }
  });
}
function openVerifierCompanyActions(btn, r) {
  popup(btn, '<div class="item" data-go="ships">Ships</div>', () => {
    location.hash = '#private/myfleet';
  });
}
function openVerifierShipActions(btn, s, sub, off) {
  // THETIS 10.2.2 (doğrulayıcı): satır türüne göre Ship › · <rejim> Monitoring Plan › · <rapor> › Edit · Download ›
  const hasMrv = fleetHasScope(s, 'MrvEts'), hasFeu = fleetHasScope(s, 'FuelEu');
  const plans = s._mpPlans || {};
  const item = (ok, label, go, verb = 'Edit') => ok ? `<div class="item">${label} <span>›</span>${sub([[go, verb]])}</div>` : off(label);
  const rows = [`<div class="item">Ship <span>›</span>${sub([['ship-view', 'View']])}</div>`];
  if (s._feu) rows.push(item(hasFeu && plans.FuelEu, 'FEU Monitoring Plan', 'feu-view'), item(true, 'FEU Report', 'feu-rp-view'));
  else if (s._er) rows.push(item(hasMrv && plans.Mrv, 'MRV Monitoring Plan', 'mp-view'), item(true, 'MRV Emission Report', 'er-view'));
  else {
    // gemi satırı: geminin son raporları da (MRV Emission Report / FEU Report › Edit)
    if (hasMrv) rows.push(item(plans.Mrv, 'MRV Monitoring Plan', 'mp-view'), item((s._ers || [])[0], 'MRV Emission Report', 'er-view'));
    if (hasFeu) rows.push(item(plans.FuelEu, 'FEU Monitoring Plan', 'feu-view'), item((s._feus || [])[0], 'FEU Report', 'feu-rp-view'));
  }
  const rep = s._feu || s._er;
  const mpFor = s._feu ? plans.FuelEu : s._er ? plans.Mrv : null;
  const dl = [...(mpFor ? [['dl-mpv', s._feu ? 'FuelEU Monitoring Plan' : 'Monitoring Plan']] : []),
    ...(rep ? [['dl-rep', s._feu ? 'FEU Report' : 'Emission Report']] : []),
    ...(rep?.vrVersion ? [['dl-vr', `Verification Report v${rep.vrVersion}`]] : []), ...(s._er?.vrVersion ? [['dl-doc', 'DoC', !s._er.docStatus || s._er.docStatus === 'Invalid']] : []),
    ...(!rep ? [['dl-csv', 'Ship data (CSV)']] : [])];
  rows.push(`<div class="item">Download <span>›</span>${sub(dl)}</div>`);
  popup(btn, rows.join(''), go => {
    if (go === 'dl-vr' || go === 'dl-doc') return fleetDownloadVr({ ...s, _er: rep }, go === 'dl-doc');
    if (go === 'dl-mpv') { location.hash = mpPath(s._imo, mpFor, 'mp-revision'); return; }
    if (go === 'dl-rep') { location.hash = erDetailPath(rep.id, 'report-revision'); return; }
    if (go === 'dl-csv') { exportCsv(LIST_PAGES.myfleet.cols, [s], `${s._imo}.csv`); return; }
    if (go === 'ship-view') location.hash = `#private/myfleet/ship/${encodeURIComponent(s._imo)}/edit/ship`;
    else if (go === 'mp-view') location.hash = mpPath(s._imo, plans.Mrv);
    else if (go === 'feu-view') location.hash = mpPath(s._imo, plans.FuelEu);
    else if (go === 'er-view') showShipEmissionReport((s._er || s._ers[0]).id);
    else if (go === 'feu-rp-view') showShipEmissionReport((s._feu || s._feus[0]).id);
  });
}
// H34: rapor yalnız Taslak / Düzeltme istendi durumunda silinebilir (doğrulanmış raporda Delete pasif)
const erDeletable = r => !r || !r.status || ['Taslak', 'DuzeltmeIstendi'].includes(r.status);
function openShipActions(btn, s) {
  const sub = items => `<div class="menu sub">${items.map(([go, label, dis]) => dis
    ? `<div class="item disabled" aria-disabled="true">${label}</div>` : `<div class="item" data-go="${go}">${label}</div>`).join('')}</div>`;
  const crud = p => [[`${p}-edit`, 'Edit'], [`${p}-clone`, 'Clone'], [`${p}-delete`, 'Delete']];
  const asg = s._assignments || [];
  // Gerçek MRV-TR filo işlemleri (yalnız gerçek gemi satırında; backend bağlı)
  // (Doğrulayıcı ata / Atamayı bitir / Sorumluluğu bırak menüden kaldırıldı — kullanıcı isteği)
  const real = '';
  const blocked = Boolean(s.alert);   // zorunlu gemi bilgisi eksik → MP / ER / Download kullanılamaz (THETIS)
  const off = label => `<div class="item disabled" aria-disabled="true">${label}</div>`;
  // gerçek gemide plan varsa Edit / Delete, yoksa Create (THETIS); prototip satırda eski menü
  if (s._imo && CURRENT_ME?.workspace === 'Dogrulayici') return openVerifierShipActions(btn, s, sub, off);
  if (s._imo && s.inFleet === false) {
    popup(btn, `<div class="item disabled" aria-disabled="true">Ship</div>
      ${s._er ? `<div class="item">MRV Emission Report <span>›</span>${sub([['er-view', 'View']])}</div>` : off('MRV Emission Report')}`,
      go => { if (go === 'er-view') showShipEmissionReport(s._er.id); });
    return;
  }
  // THETIS: yalnız şirketin üstlendiği yasal kapsamın (MRV/ETS · Fuel EU) işlemleri açıktır
  const hasMrv = fleetHasScope(s, 'MrvEts'), hasFeu = fleetHasScope(s, 'FuelEu');
  const planItems = (p, regime) => !s._imo ? crud(p)
    : (s._mpPlans || {})[regime] ? [[`${p}-edit`, 'Edit'], [`${p}-clone`, 'Clone'], [`${p}-delete`, 'Delete']] : [[`${p}-create`, 'Create']];
  popup(btn, `${real}
    <div class="item">Ship <span>›</span>${sub([['ship-edit', 'Edit'], ['ship-rm-mrv', 'Remove from MRV/ETS fleet', !hasMrv], ['ship-rm-feu', 'Remove from Fuel EU fleet', !hasFeu]])}</div>
    ${blocked || !hasMrv ? off('MRV Monitoring Plan') : `<div class="item">MRV Monitoring Plan <span>›</span>${sub(planItems('mp', 'Mrv'))}</div>`}
    ${!hasMrv && s._er ? `<div class="item">MRV Emission Report <span>›</span>${sub([['er-edit', 'View']])}</div>`   /* B17: kapsamı bırakılmış geminin kısmi raporu açılıp gönderilebilir */
      : blocked || !hasMrv ? off('MRV Emission Report') : `<div class="item">MRV Emission Report <span>›</span>${sub(!s._imo || s._er ? [['er-edit', 'Edit'], ['er-delete', 'Delete', !erDeletable(s._er)]] : [['er-create', 'Create']])}</div>`}
    ${blocked || !hasFeu ? off('FEU Monitoring Plan') : `<div class="item">FEU Monitoring Plan <span>›</span>${sub(planItems('feu', 'FuelEu'))}</div>`}
    ${s._imo ? (!hasFeu && s._feu ? `<div class="item">FEU Report <span>›</span>${sub([['feu-rp-edit', 'View']])}</div>`
      : blocked || !hasFeu ? off('FEU Report') : `<div class="item">FEU Report <span>›</span>${sub(s._feu ? [['feu-rp-edit', 'Edit'], ['feu-rp-delete', 'Delete', !erDeletable(s._feu)]] : [['feu-rp-create', 'Create']])}</div>`) : ''}
    ${blocked ? off('Download') : `<div class="item">Download <span>›</span>${sub([['dl-mp', 'Monitoring plan'], ['dl-csv', 'Ship data (CSV)'],
      ...(s._er?.vrVersion ? [['dl-vr', `Verification Report v${s._er.vrVersion}`], ['dl-doc', 'DoC', !s._er.docStatus || s._er.docStatus === 'Invalid']] : [])])}</div>`}`,
  async (go, it) => {
    // --- gerçek backend işlemleri (atama/dönem değişince erişim değişir) ---
    if (go === 'mrv-assign') return openAssignVerifier(s);
    if (go === 'mrv-release') {
      if (!confirm(`Release responsibility — ${s.name}? The ship leaves your fleet and active assignments are closed.`)) return;
      try { await api.releaseShip(s._imo); await reloadFleet(); toast('Responsibility released'); } catch (e) { toast((e && e.message) || 'The action could not be completed.'); }
      return;
    }
    if (go.indexOf('mrv-unassign:') === 0) {
      try { await api.unassignVerifier(s._imo, go.split(':')[1]); await reloadFleet(); toast('Atama bitirildi'); } catch (e) { toast((e && e.message) || 'The action could not be completed.'); }
      return;
    }
    // Ship › Edit → gemi sayfası, Ship sekmesi (THETIS)
    if (go === 'ship-edit') {
      const id = s._imo || s.imo;
      if (id) { location.hash = `#private/myfleet/ship/${encodeURIComponent(id)}/edit/ship`; return; }
    }
    // Ship › Remove from MRV/ETS fleet → sorumluluk dönemini kapatır (gerçek backend)
    if (go === 'ship-rm-mrv' || go === 'ship-rm-feu') {
      const feuScope = go === 'ship-rm-feu';
      if (!s._imo) { toast(`${feuScope ? 'Remove from Fuel EU fleet' : 'Remove from MRV/ETS fleet'} — ${s.name}`); return; }
      // THETIS: "Remove ship" bilgilendirmesi → Remove → "Confirm removing ship" → Confirm Removal → o kapsamın filosundan düşer
      const ver = (s._assignments || []).filter(a => feuScope ? a.regime === 'FuelEu' : a.regime !== 'FuelEu').map(a => a.verifierName).filter(Boolean)[0];
      const info = modal('Remove ship', `<div class="rm-ship-text">
        <p>Please note that, since 5 June 2023, where a change of company occurs during a reporting period, the previous company shall submit a verified
          partial emissions report through MRV-TR to the new company, the flag State, the Commission, and - as of January 2024 only - the administering
          authority responsible. Changes from the ISM Company to the shipowner (and conversely) are considered changes of company.</p>
        <p>When removing a ship from the fleet the following should be noted:</p>
        <ul>
          <li>The new company claiming the responsibility of the ship "${esc(s.name)}" will have access to its latest verified Emission Report and Document of Compliance;</li>
          ${ver ? `<li>Current Verifier "${esc(ver)}" will no longer be associated to the ship;</li>` : ''}
          <li>The verifier of the company assuming the responsibility of the ship will be able to consult the latest assessed Monitoring Plan;</li>
          <li>Any on-going voluntary reporting on a per-voyage basis will be made available to the company taking over;</li>
          <li>All documents which have been uploaded in the Document tab will be made available to the new company taking over;</li>
          <li>The effect date of the ship no longer in company will be defined once the company adding the ship to their fleet sets the date of effect of taking over.</li>
        </ul></div>`,
        '<button type="button" class="btn" id="rmGo">Remove</button><button type="button" class="btn" id="rmNo">Cancel</button>',
        { className: 'mp-xml-dialog rm-ship-dialog' });
      $('#rmNo', info.el).onclick = info.close;
      $('#rmGo', info.el).onclick = () => {
        info.close();
        const sure = modal('Confirm removing ship', `<div class="rm-ship-text">
          <p>Ship "${esc(s.name)}" IMO "${esc(s.imo)}" will be removed from your ${feuScope ? 'Fuel EU' : 'MRV/ETS'} fleet list.</p>
          <p>Processed data will still be available for consultation in My Fleet list using the "In Fleet" filter set to "No".</p></div>`,
          '<button type="button" class="btn" id="rmYes">Confirm Removal</button><button type="button" class="btn" id="rmCancel">Cancel</button>',
          { className: 'mp-xml-dialog rm-ship-dialog' });
        $('#rmCancel', sure.el).onclick = sure.close;
        $('#rmYes', sure.el).onclick = async () => {
          sure.close();
          try { await api.releaseShip(s._imo, feuScope ? 'FuelEu' : 'MrvEts'); await reloadFleet(); } catch (e) { toast((e && e.message) || 'Error'); }
        };
      };
      return;
    }
    if (s._imo && /^(mp|feu)-(edit|create|delete|clone)$/.test(go)) {
      const [p, act] = go.split('-'), regime = p === 'mp' ? 'Mrv' : 'FuelEu';
      if (act === 'clone') {
        const src = (s._mpPlans || {})[regime];
        if (src) openMpCloneDialog({ planId: src.id, regime, imo: s._imo, after: () => route() });
        return;
      }
      if (act !== 'delete') { openRealPlan(s, regime, act); return; }
      const plan = (s._mpPlans || {})[regime];
      if (!plan) return;
      if (!['Taslak', 'Revizyonda'].includes(plan.status)) { toast('Only a monitoring plan in Draft or Under Revision status can be deleted.'); return; }
      const w = modal('Delete', `<div class="annual-fill-message"><span class="annual-fill-icon" aria-hidden="true">!</span>
        <p>The ${MP_REGIME[regime].title} of ${esc(s.name)} will be deleted. Do you want to continue?</p></div>`,
        '<button type="button" class="btn" id="mpDelYes">Confirm</button><button type="button" class="btn" id="mpDelNo">Cancel</button>', { className: 'annual-fill-dialog' });
      $('#mpDelNo', w.el).onclick = w.close;
      $('#mpDelYes', w.el).onclick = async () => {
        try { await api.planAction(plan.id, 'delete'); w.close(); toast('Monitoring plan deleted'); await reloadFleet(); }
        catch (e) { toast((e && e.message) || 'Could not delete the monitoring plan.'); }
      };
      return;
    }
    // MRV Emission Report (THETIS): Create → dönem seçimi; Edit / Delete satırın raporu üzerinde
    if (go === 'er-create' && s._imo) { openEmissionReportParticulars(s._imo); return; }
    if (go === 'er-edit' && s._er) { showShipEmissionReport(s._er.id); return; }
    if (go === 'er-delete' && s._er) { openErDelete(s._er, async () => { toast('Emission report deleted'); await reloadFleet(); }); return; }
    // FEU Report (THETIS): Create → "FuelEU Report particulars"; Edit / Delete satırın FEU raporu üzerinde
    if (go === 'feu-rp-create' && s._imo) { openFeuReportParticulars(s._imo); return; }
    if (go === 'feu-rp-edit' && s._feu) { showShipEmissionReport(s._feu.id); return; }
    if (go === 'feu-rp-delete' && s._feu) { openErDelete(s._feu, async () => { toast('FuelEU report deleted'); await reloadFleet(); }); return; }
    if (go === 'dl-mp' && s._imo) {
      const plan = (s._mpPlans || {}).Mrv || (s._mpPlans || {}).FuelEu;
      if (plan) location.hash = mpPath(s._imo, plan, 'mp-revision'); else toast('No monitoring plan has been created for this ship.');
      return;
    }
    // --- prototip (ilgili milestone'da gerçeğe dönecek) ---
    const label = `${it.closest('.sub').parentElement.firstChild.textContent.trim()} › ${it.textContent}`;
    if (go === 'mp-edit') location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`;
    else if (go === 'dl-csv') exportCsv(LIST_PAGES.myfleet.cols, [s], `${s.imo}.csv`);
    else if (go === 'dl-vr' || go === 'dl-doc') fleetDownloadVr(s, go === 'dl-doc');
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
  const noVerifier = s._imo && fleetHasScope(s, 'MrvEts') && !(s._assignments || []).some(a => /mrv/i.test(a.regime));
  const mpSt = regime => { const p = (s._mpPlans || {})[regime]; return p ? (MP_STATUS_EN[p.status] || p.status) : ''; };
  $('#view').innerHTML = `${messageBoardHtml('myfleet')}
  ${noVerifier ? `<div class="ship-info-band"><b>ℹ Info!</b> Ship ${esc(s.name)} has no MRV verifier assigned</div>` : ''}
  <section class="detail">
    <div class="bar">
      <button class="btn" id="toFleet">MyFleet</button>
      <button class="btn dark" id="shipBtn">Ship</button>
      <button class="btn split" id="mpMenu">Monitoring Plan<i></i></button>
      <button class="btn split" id="erMenu">Emission Report<i></i></button>
      <span class="right">
        <button class="btn split" id="dlBtn">Download<i></i></button>
        <button class="btn" id="printBtn">Print to PDF</button>
        <button class="btn" id="histBtn">Data history</button>
      </span>
    </div>
    <div class="summary mp">
      ${field('IMO', s.imo)}${field('Name', s.name)}${field('MRV MP status', mpSt('Mrv'))}${field('MRV ER status', s.er || '')}
      ${field('Ship type', s.type || '')}${fieldHtml('Flag', flag(s.flag))}${field('FEU MP status', mpSt('FuelEu'))}${field('FEU RP status', s._feus?.[0] ? erDetailStatus(s._feus[0].status) : '')}
    </div>
    <div class="tabs mp-tabs">${SHIP_TABS.map(([k, l]) => `<button data-stab="${k}"${k === tab ? ' class="active"' : ''}>${esc(l)}</button>`).join('')}</div>
    <div id="shipTab"><span class="l">loading…</span></div>
  </section>`;
  bindMessageBoard('myfleet');
  $('#toFleet').onclick = () => { location.hash = '#private/myfleet'; };
  $('#printBtn').onclick = () => pagePdf($('#view'), `Ship ${s.name || ''} (IMO ${s.imo || ''})`, `ship_${s.imo || ''}`);
  // Download: Monitoring plan (MP revision sekmesi) · Emission report (Report revision) · Verification report / DoC · Ship data (CSV)
  $('#dlBtn').onclick = e => {
    e.stopPropagation();
    const plans = s._mpPlans || {}, er = (s._ers || [])[0];
    const items = [...(plans.Mrv ? [['mrv-mp', 'MRV Monitoring Plan']] : []), ...(plans.FuelEu ? [['feu-mp', 'FEU Monitoring Plan']] : []),
      ...(er ? [['er', `Emission Report ${er.period}`]] : []), ...(er?.vrVersion ? [['vr', `Verification Report v${er.vrVersion}`]] : []),
      ...(er?.docStatus && er.docStatus !== 'Invalid' ? [['doc', 'DoC']] : []), ['csv', 'Ship data (CSV)']];
    popup(e.currentTarget, items.map(([g, l]) => `<div class="item" data-go="${g}">${esc(l)}</div>`).join(''), go => {
      if (go === 'mrv-mp') location.hash = mpPath(s._imo, plans.Mrv, 'mp-revision');
      else if (go === 'feu-mp') location.hash = mpPath(s._imo, plans.FuelEu, 'mp-revision');
      else if (go === 'er') location.hash = erDetailPath(er.id, 'report-revision');
      else if (go === 'vr' || go === 'doc') fleetDownloadVr({ ...s, _er: er }, go === 'doc');
      else exportCsv(LIST_PAGES.myfleet.cols, [s], `${s._imo || s.imo}.csv`);
    });
  };
  $('#histBtn').onclick = async () => {
    let ev = [];
    try { ev = (await api.shipHistory(s._imo || s.imo)).events || []; } catch (err) { toast((err && err.message) || 'The data history could not be loaded.'); return; }
    const w = modal(`Data history — ${s.name}`, `<table class="grid cfg-grid"><thead><tr><th>Date ↓</th><th>Event</th><th>Company / Verifier</th><th>Details</th></tr></thead>
      <tbody>${ev.length ? ev.map(x => `<tr><td>${esc(fmtDMY(x.date))}</td><td>${esc(x.event)}</td><td>${esc(x.entity)}</td><td>${esc(x.detail)}</td></tr>`).join('')
        : '<tr><td colspan="4">No records found!</td></tr>'}</tbody></table>`,
      '<button type="button" class="btn" id="dhClose">Close</button>', { className: 'cfg-dialog' });
    $('#dhClose', w.el).onclick = w.close;
  };
  $('#mpMenu').onclick = e => { e.stopPropagation(); popup(e.currentTarget, `<div class="item" data-go="Mrv">MRV Monitoring Plan</div>${s._imo ? '<div class="item" data-go="FuelEu">FEU Monitoring Plan</div>' : ''}`, go => {
    if (s._imo) { if (s.alert) toast(s.alert); else openRealPlan(s, go); return; }
    location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`; }); };
  $('#erMenu').onclick = e => { e.stopPropagation(); openShipEmissionReportMenu(e.currentTarget, imo); };
  $('#view').querySelectorAll('[data-stab]').forEach(b => b.onclick = () => { location.hash = `#private/myfleet/ship/${encodeURIComponent(imo)}/edit/${b.dataset.stab}`; });
  renderShipTab(imo, tab);
}

/* Ship sekmesi (THETIS gemi künyesi + Owner). Alan düzeni MP_FIELDS.ship/owner ile aynı;
   veri MP'den AYRI saklanır (MP'nin kendi kopyası etkilenmez). */
const shipParticularsKey = imo => 'shipParticulars:' + imo;
function shipParticulars(s) {
  const p = {
    ship: { imo: s.imo || '', name: s.name || '', flag: s.flag || '', type: s.type || '', gt: s.gt ?? '', registry: '', psc: '', dwt: '', home: '', ice: '', classSoc: '', eff: '', other: '' },
    owner: { number: '', name: '', tax: '', contact: '', email: '', phone: '', address: '', city: '', country: '', ppb: '' },
  };
  // THETIS C09: sunucudaki kayıt (yoksa bu tarayıcıdaki eski kayıt)
  let saved = s._particulars || null;
  if (!saved) { try { saved = JSON.parse(localStorage.getItem(shipParticularsKey(s.imo)) || 'null'); } catch (e) { saved = null; } }
  if (saved) { Object.assign(p.ship, saved.ship || {}); Object.assign(p.owner, saved.owner || {}); }
  // Name / Ship type / Flag gemi kaydından
  Object.assign(p.ship, { imo: s.imo || '', name: s.name || p.ship.name, type: s.type || p.ship.type, flag: s.flag || p.ship.flag });
  return p;
}
function renderShipParticulars(box, s) {
  const p = shipParticulars(s);
  const canWrite = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  // THETIS C09: Ship sekmesi görünümü + Edit → "Ship" penceresi (Ship Particulars / Owner)
  box.innerHTML = mpShipTabHtml(p, canWrite, false);
  $('#mpShipEdit', box).onclick = () => openMpShipDialog(p, async next => {
    await api.updateShipParticulars(s._imo || s.imo, { name: next.ship.name, shipType: next.ship.type, flag: next.ship.flag,
      particulars: { ship: next.ship, owner: next.owner } });
    try { localStorage.removeItem(shipParticularsKey(s.imo)); } catch (e) { /* yok */ }
    // gemi sayfasında kal: özet (Ship type, Flag…) ve Ship sekmesi güncellenir
    if (CURRENT_ME) await loadRealShips(CURRENT_ME);
    route();
  }, { shipPage: true });
}

// Ship › Voyage figures: geminin seferlerinden raporlama dönemi bazında özet (MRV kayıtları)
async function renderShipFigures(imo, box) {
  box.innerHTML = '<span class="l">loading…</span>';
  let voyages = [];
  try { voyages = (await api.shipVoyages(imo)).voyages || []; } catch (e) { /* boş */ }
  if (!box.isConnected) return;
  const by = new Map();
  for (const v of voyages) {
    const rec = (v.records || []).find(r => r.regime === 'Mrv');
    const period = rec?.period || +(v.departureDate || '').slice(0, 4);
    if (!period) continue;
    const g = by.get(period) || { n: 0, dist: 0, hours: 0, fuel: 0, co2: 0, port: 0 };
    const port = (v.fuels || []).length > 0 && v.fuels.every(f => f.category === 'Within port');
    if (port) g.port++; else g.n++;
    g.dist += +v.distanceNm || 0; g.hours += +v.seaHours || 0;
    g.fuel += (v.fuels || []).reduce((t, f) => t + (+f.mass || 0), 0);
    g.co2 += +(rec?.total || 0);
    by.set(period, g);
  }
  const rows = [...by.entries()].sort((a, b) => b[0] - a[0]);
  const n2 = x => num(Math.round(x * 100) / 100);
  box.innerHTML = rows.length ? `<table class="grid cfg-grid ship-figures"><thead><tr><th>Reporting period ↓</th><th>Voyages</th><th>Port calls</th>
      <th>Distance travelled<br><small>[n miles]</small></th><th>Time at sea<br><small>[hours]</small></th>
      <th>Fuel consumption<br><small>[m tonnes]</small></th><th>CO<sub>2eq</sub> emissions<br><small>[m tonnes]</small></th></tr></thead>
    <tbody>${rows.map(([p, g]) => `<tr><td>${p}</td><td>${g.n}</td><td>${g.port}</td><td>${n2(g.dist)}</td><td>${n2(g.hours)}</td><td>${n2(g.fuel)}</td><td>${n2(g.co2)}</td></tr>`).join('')}</tbody></table>
    <div class="pager">${pagerHtml(1, 1)}<span class="cfg-count">Displaying 1 - ${rows.length} of ${rows.length}</span></div>`
    : '<div class="port-emissions-empty" role="status">No Voyage emissions have been added</div>';
}
// Ship › Publication of information: AB MRV Tüzüğü (EU) 2015/757 Madde 21 — doğrulanmış raporlardan kamuya açıklanacak bilgiler
async function renderShipPublication(imo, box, s) {
  box.innerHTML = '<span class="l">loading…</span>';
  const verified = (s._ers || []).filter(r => ['Dogrulandi', 'IdareyeSunuldu', 'IdariKararVerildi'].includes(r.status));
  const details = await Promise.all(verified.map(r => api.emissionReport(r.id).catch(() => null)));
  if (!box.isConnected) return;
  const p = shipParticulars(s), sh = p.ship;
  const n2 = x => x == null || x === '' ? '' : num(Math.round(+x * 100) / 100);
  const rows = verified.map((r, i) => ({ r, d: details[i] || {} })).sort((a, b) => b.r.period - a.r.period);
  box.innerHTML = `<p class="pub-intro">Information made public by the European Commission by 30 June of each year (Regulation (EU) 2015/757, Article 21),
      based on the verified emission reports of the ship.</p>
    <div class="mp-ship-grid pub-ship">
      <span class="k">IMO</span><span class="v">${esc(s.imo)}</span><span class="k">Name</span><span class="v">${esc(s.name)}</span>
      <span class="k">Ship type</span><span class="v">${esc(s.type || '')}</span>
      <span class="k">Port of registry</span><span class="v">${esc(sh.registry || '')}</span><span class="k">Home port</span><span class="v">${esc(sh.home || '')}</span>
      <span class="k">Technical efficiency</span><span class="v">${esc(mpEffText(sh))}</span>
    </div>
    ${rows.length ? `<table class="grid cfg-grid pub-grid"><thead><tr><th>Reporting period ↓</th><th>Total CO<sub>2</sub> emissions<br><small>[m tonnes]</small></th>
      <th>Total fuel consumption<br><small>[m tonnes]</small></th><th>Time at sea<br><small>[hours]</small></th>
      <th>CO<sub>2</sub> per distance<br><small>[kg / n mile]</small></th><th>DoC issue date</th><th>DoC expiry date</th><th>Verifier</th><th>Publication date</th></tr></thead>
      <tbody>${rows.map(({ r, d }) => `<tr><td>${esc(r.period)}</td><td>${n2(r.total)}</td><td>${n2(d.fuelConsumption)}</td><td>${n2(d.seaHours)}</td>
        <td>${d.distanceNm ? n2(r.total * 1000 / d.distanceNm) : ''}</td><td>${esc(fmtDMY(r.docIssueDate || ''))}</td><td>${esc(fmtDMY(r.docExpiryDate || ''))}</td>
        <td>${esc(d.verifier || '')}</td><td>30-06-${+r.period + 1}</td></tr>`).join('')}</tbody></table>`
      : '<div class="port-emissions-empty" role="status">No verified emission report available for publication</div>'}`;
}

async function renderShipTab(imo, tab) {
  const box = document.getElementById('shipTab'); if (!box) return;
  // doğrulayıcı / salt okuyucu: gemi verileri salt okunur (ekleme / yükleme / silme yok)
  box.classList.toggle('ship-ro', CURRENT_ME?.workspace !== 'Sirket' || CURRENT_ME?.orgRole === 'SaltOkuyucu');
  const s = SHIPS.find(x => x._imo === imo || x.imo === imo) || {};
  // Bilgi sekmeleri
  if (tab === 'ship') { renderShipParticulars(box, s); return; }
  if (tab === 'company') return renderShipCompany(imo, box, s);
  if (tab === 'verifier') return renderShipVerifier(imo, box, s);
  if (tab === 'docs') return renderShipDocs(imo, box);
  if (tab === 'figures') return renderShipFigures(imo, box);
  if (tab === 'publication') return renderShipPublication(imo, box, s);
  if (tab === 'port') return renderPortEmissions(imo, box, s.companyName || CURRENT_ME?.organizationName || '');
  if (tab === 'annual') return renderAnnualEmissions(imo, box, s.companyName || CURRENT_ME?.organizationName || '');

  // Voyage emissions (THETIS listesi) — rapor bu kayıtlardan toplulaştırılır
  return renderVoyageEmissions(imo, box, s.companyName || CURRENT_ME?.organizationName || '');
}

/* ===================== Config (THETIS C03 Config Company): Users + Companies ===================== */
const CFG_NATURES = ['Charter', 'ISM Company', 'Manager', 'Other', 'Shipowner'];
const EU_MEMBER_STATES = ['Austria', 'Belgium', 'Bulgaria', 'Croatia', 'Cyprus', 'Czechia', 'Denmark', 'Estonia', 'Finland', 'France', 'Germany', 'Greece',
  'Hungary', 'Ireland', 'Italy', 'Latvia', 'Lithuania', 'Luxembourg', 'Malta', 'Netherlands', 'Poland', 'Portugal', 'Romania', 'Slovakia', 'Slovenia',
  'Spain', 'Sweden'];
const CFG_PREFILL = ['ISM Company', 'Shipowner'];   // THETIS ana veritabanından ön-doldurma yalnız bunlarda
const CFG_COUNTRIES = ['Türkiye', 'Malta', 'Portugal', 'Greece', 'Cyprus', 'Germany', 'Netherlands', 'Italy', 'Spain', 'France',
  'Belgium', 'Denmark', 'Norway', 'United Kingdom', 'Liberia', 'Marshall Islands', 'Panama', 'Singapore', 'Hong Kong', 'Bahamas'];
// THETIS main database örneği (Search company) — seçilince alanlar ön-doldurulur, sonra düzenlenebilir
const CFG_DIRECTORY = [
  ['5428562', 'Mike Wood Shipping', 'Rua Augusta 100', 'Lisbon', 'Portugal'],
  ['4068111', 'Arkas Denizcilik ve Nakliyat A.S.', 'Burgaz Caddesi 3, Tuzla', 'Istanbul', 'Türkiye'],
  ['1000101', '1st International Seafood', 'Harbour Road 1', 'Piraeus', 'Greece'],
  ['1000102', '3M Overseas', 'Strand Street 12', 'Valletta', 'Malta'],
  ['1000103', '4 Seasons Shipping Pte Ltd', 'Marina Boulevard 8', 'Singapore', 'Singapore'],
  ['1000104', '7 Seas Ship Management Pte Ltd', 'Raffles Place 1', 'Singapore', 'Singapore'],
  ['1000105', '7Seas Maritime Co SA', 'Akti Miaouli 45', 'Piraeus', 'Greece'],
  ['1000106', 'A&J Sea Trading Co Ltd', 'Arch. Makarios Ave 22', 'Limassol', 'Cyprus'],
  ['1000107', 'A M Seafoods Ltd', 'Dock Street 4', 'Valletta', 'Malta'],
  ['1000108', 'A-P Seaways Shipping', 'Esplanaden 50', 'Copenhagen', 'Denmark'],
];
const cfgKey = () => 'cfgCompanies:' + (CURRENT_ME?.organizationId || 'demo');
// Config › Companies SUNUCUDA (api/config/companies); oturumda önbellek. Eski sürümde tarayıcıda kalanlar ilk girişte aktarılır.
let CFG_COMPANIES = [], CFG_CAN_WRITE = false;
function cfgCompanies() { return CFG_COMPANIES; }
const cfgPayload = c => ({ ref: c.id, nature: c.nature, number: c.number, name: c.name, address: c.address, city: c.city, country: c.country,
  ppb: c.ppb, registration: c.registration, logo: c.logo, contact: c.contact || null });
async function loadCfgCompanies() {
  if (CURRENT_ME?.workspace !== 'Sirket') { CFG_COMPANIES = []; CFG_CAN_WRITE = false; return; }
  const fetchAll = async () => { const r = await api.configCompanies(); CFG_COMPANIES = r.companies || []; CFG_CAN_WRITE = !!r.canWrite; };
  try { await fetchAll(); dataWarning('companies', null); }
  catch (e) { CFG_COMPANIES = []; dataWarning('companies', `The companies could not be loaded: ${(e && e.message) || e}`); return; }
  let local = []; try { local = JSON.parse(localStorage.getItem(cfgKey()) || '[]'); } catch (e) { local = []; }
  if (local.length && CFG_CAN_WRITE) {
    try {
      // eski logolar yalnız dosya adıydı (resim değil) → aktarılmaz
      await api.importConfigCompanies(local.map(c => ({ ...cfgPayload(c), logo: /^data:image\//.test(c.logo || '') ? c.logo : null })));
      localStorage.removeItem(cfgKey());
      await fetchAll();
    } catch (e) { /* bir sonraki girişte yeniden denenir */ }
  }
}
// THETIS Company ID: sıralı (101, 102, …)


function renderConfig(tab) {
  const isVer = CURRENT_ME?.workspace === 'Dogrulayici';
  if (CURRENT_ME?.workspace === 'Sirket' && !PARTNERSHIPS) { loadPartnerships().then(() => renderConfig(tab)); }
  const isFlag = state.role === 'flagstate';
  // H36: idarenin Config ekranında şirket bileşenleri (Companies sekmesi, şirket uyarı bandı) yok
  const isAuth = state.role === 'authority', own = isVer || isFlag || isAuth;   // kendi şehir/ülkesi (şirket kaydı yok)
  const TABS = isVer ? [['users', 'Users'], ['verifiers', 'Verifiers']] : isFlag ? [['users', 'Users'], ['flag', 'Flag']]
    : isAuth ? [['users', 'Users']] : [['users', 'Users'], ['companies', 'Companies']];
  tab = tab || state.cfgTab || 'users';
  if (!TABS.some(([k]) => k === tab)) tab = 'users';
  state.cfgTab = tab;
  const me = CURRENT_ME || {};
  const companies = own ? [] : cfgCompanies();
  const band = isFlag || isAuth ? '' : isVer ? cfgPartnerBand() : !companies.length
    ? COMPANY_PENDING_BAND
    : cfgPartnerBand();
  $('#view').innerHTML = `${band}
  <section class="detail cfg">
    <div class="cfg-summary">
      ${field('Name', me.fullName || me.userName || '')}${field('Status', 'Active')}${field('City', me.city || companies[0]?.city || '')}
      ${field('Entity', cfgEntity())}${field('Email', me.email || `${me.userName || 'user'}@mrv.local`)}${field('Country', me.country || companies[0]?.country || '')}
    </div>
    <div class="tabs">${TABS.map(([k, l]) =>
      `<button data-cfg-tab="${k}"${k === tab ? ' class="active"' : ''}>${l}</button>`).join('')}</div>
    <div id="cfgBody"></div>
  </section>`;
  $('#view').querySelectorAll('[data-cfg-tab]').forEach(b => b.onclick = () => renderConfig(b.dataset.cfgTab));
  if (isVer) fillPartnerBand();
  if (companies.length && PARTNERSHIPS) fillPartnerBand();
  const body = $('#cfgBody');
  if (tab === 'users') {
    // Kullanıcılar sunucudan (kurumun tüm kullanıcıları); Add User → gerçek giriş yapabilen "created user"
    let users = [], canManage = false, shownUsers = [], availableFlags = [];
    const fmtLogin = v => v ? `${fmtDMY(v)}<br>${new Date(v).toTimeString().slice(0, 5)}` : '';
    let nameDir = 1;   // H24: Name sütunu sıralanır (↑ / ↓)
    const draw = input => {
      const rows = input.slice().sort((a, b) => nameDir * String(a.name || '').localeCompare(String(b.name || '')));
      shownUsers = rows;
      const th = $('#cfgUserNameTh', body); if (th) th.textContent = `Name ${nameDir > 0 ? '↑' : '↓'}`;
      // H54: düzenlenemeyen satırda Actions pasif (tıklanınca hiçbir şey olmayan Edit gösterilmez)
      $('#cfgUserRows', body).innerHTML = rows.length ? rows.map((u, i) => `<tr><td><button class="btn split" data-cfg-user="${i}"${u.editable === false ? ' disabled title="You cannot edit this user"' : ''}>Actions<i></i></button></td>
        <td>${esc(u.userName)}</td><td>${esc(u.name)}</td><td class="cfg-ellipsis" title="${esc(u.email)}">${esc(u.email)}</td>${
          isFlag ? `<td class="cfg-flags" title="${esc((u.flags || []).join(', '))}">${(u.flags || []).map(esc).join('<br>')}</td>` : ''}<td>${fmtLogin(u.lastLogin)}</td>
        <td>${esc(fmtDMY(u.expiryDate) || '')}</td><td>${esc(u.status)}</td></tr>`).join('')
        : `<tr><td colspan="${isFlag ? 8 : 7}">No records found!</td></tr>`;
      $('#cfgUserCount', body).textContent = rows.length ? `Displaying 1 - ${rows.length} of ${rows.length}` : 'No data to display';
    };
    const statusSel = '<label>Status<select name="status"><option>Active</option><option>Inactive</option><option value="">All</option></select></label>';
    body.innerHTML = `<form class="cfg-filter${isFlag ? ' cfg-filter-flag' : ''}" id="cfgUserFilter">
        ${isFlag ? `<label>Username<input name="userName"></label>${statusSel}<label>Name<input name="name"></label>
          <label>Flags<select name="flag" id="cfgUserFlagSel"><option value="">Select</option></select></label>`
          : `<label>Name<input name="name"></label><label>Username<input name="userName"></label>${statusSel}`}
        <div class="cfg-filter-btns"><button class="btn" type="submit">Search</button><button class="btn" type="reset">Reset</button></div></form>
      <table class="grid cfg-grid${isFlag ? ' cfg-grid-flag' : ''}"><thead><tr><th></th><th>Username</th><th id="cfgUserNameTh" style="cursor:pointer">Name ↑</th><th>Email</th>${isFlag ? '<th>Flag</th>' : ''}<th>Last Login</th><th>Expiry date</th><th>Status</th></tr></thead>
        <tbody id="cfgUserRows"><tr><td colspan="${isFlag ? 8 : 7}">Loading…</td></tr></tbody></table>
      <div class="pager">${pagerHtml(1, 1)}<a class="exp" data-cfg-exp="pdf">PDF</a><a class="exp" data-cfg-exp="xls">XLS</a><a class="exp" data-cfg-exp="csv">CSV</a><span class="cfg-count" id="cfgUserCount"></span></div>
      <div class="pagebtns"><button class="btn" id="cfgAddUser" disabled>Add User</button></div>`;
    // H24 / H74: ad sıralaması ve dışa aktarma bağlantıları çalışır
    $('#cfgUserNameTh', body).onclick = () => { nameDir = -nameDir; draw(shownUsers); };
    const USER_COLS = [{ key: 'userName', label: 'Username' }, { key: 'name', label: 'Name' }, { key: 'email', label: 'Email' },
      { key: 'lastLogin', label: 'Last Login', value: u => u.lastLogin ? fmtDMY(u.lastLogin) : '' },
      { key: 'expiryDate', label: 'Expiry date', value: u => fmtDMY(u.expiryDate) || '' }, { key: 'status', label: 'Status' }];
    body.querySelectorAll('[data-cfg-exp]').forEach(a => a.onclick = () => {
      const t = a.dataset.cfgExp;
      if (t === 'pdf') exportPdf(USER_COLS, shownUsers, 'users.pdf', 'Users');
      else if (t === 'xls') exportXls(USER_COLS, shownUsers, 'users.xls');
      else exportCsv(USER_COLS, shownUsers, 'users.csv');
    });
    const f = $('#cfgUserFilter', body);
    const apply = () => {
      const q = Object.fromEntries(new FormData(f));
      draw(users.filter(u => (!q.name || (u.name || '').toLowerCase().includes(q.name.toLowerCase())) &&
        (!q.userName || (u.userName || '').toLowerCase().includes(q.userName.toLowerCase())) && (!q.status || u.status === q.status)
        && (!q.flag || (u.flags || []).includes(q.flag)))
        .sort((a, b) => (a.name || '').localeCompare(b.name || '')));
    };
    const load = async () => {
      try { ({ users, canManage } = await api.configUsers().then(r => { availableFlags = r.availableFlags || []; return r; })); }
      catch (e) { users = [{ userName: me.userName || '', name: me.fullName || '', email: me.email || '', status: 'Active' }]; }
      if (!body.isConnected) return;
      const fs = $('#cfgUserFlagSel', body);
      if (fs) fs.innerHTML = '<option value="">Select</option>' + availableFlags.map(f => `<option>${esc(f)}</option>`).join('');
      $('#cfgAddUser', body).disabled = !canManage;
      apply();
    };
    f.onsubmit = e => { e.preventDefault(); apply(); };
    f.onreset = () => setTimeout(apply);
    load();
    body.onclick = e => {
      const b = e.target.closest('[data-cfg-user]'); if (!b) return; e.stopPropagation();
      const u = shownUsers[Number(b.dataset.cfgUser)];
      if (!u) return;
      // E2: kurum yöneticisi başka kullanıcıyı pasifleştirir / yeniden etkinleştirir (kayıt silinmez; pasif kullanıcı giriş yapamaz)
      const self = u.userName === CURRENT_ME?.userName;
      const act = canManage && !self ? `<div class="item" data-go="${u.deactivated ? 'reactivate' : 'deactivate'}">${u.deactivated ? 'Reactivate user' : 'Deactivate user'}</div>` : '';
      popup(b, `<div class="item${u.editable === false ? ' disabled' : ''}" data-go="edit">Edit</div>${act}`, async go => {
        if (go === 'edit') { if (u.editable !== false) openCfgUser(load, u, availableFlags, canManage); return; }
        const on = go === 'reactivate';
        if (!window.confirm(`${u.name || u.userName} (${u.userName})\n\n${on ? 'Reactivate this user? The user will be able to log in again.'
          : 'Deactivate this user? The user will no longer be able to log in or receive emails. The record and its history are kept and the user can be reactivated later.'}`)) return;
        try { await api.setConfigUserActive(u.id, on); toast(on ? 'User reactivated' : 'User deactivated'); load(); }
        catch (err) { toast((err && err.message) || 'The action could not be completed.'); }
      });
    };
    $('#cfgAddUser', body).onclick = () => openCfgUser(load, null, availableFlags, canManage);
    return;
  }
  if (tab === 'flag') {
    // THETIS Flag State › Flag: ülkenin bayrakları ve bu bayraklara atanmış kullanıcılar
    body.innerHTML = `<table class="grid cfg-grid"><thead><tr><th>Flag ↑</th><th>Users</th></tr></thead>
      <tbody id="cfgFlagRows"><tr><td colspan="2">Loading…</td></tr></tbody></table>
      <div class="pager">${pagerHtml(1, 1)}<span class="cfg-count" id="cfgFlagCount"></span></div>`;
    api.configUsers().then(r => {
      if (!body.isConnected) return;
      const list = r.availableFlags || [];
      $('#cfgFlagRows', body).innerHTML = list.length ? list.map(f => `<tr><td>${esc(f)}</td><td>${r.users.filter(u => (u.flags || []).includes(f))
        .map(u => esc(u.name || u.userName)).join('<br>')}</td></tr>`).join('') : '<tr><td colspan="2">No records found!</td></tr>';
      $('#cfgFlagCount', body).textContent = list.length ? `Displaying 1 - ${list.length} of ${list.length}` : 'No data to display';
    }).catch(e => { if (body.isConnected) $('#cfgFlagRows', body).innerHTML = `<tr><td colspan="2">${esc(e.message || 'The flags could not be loaded.')}</td></tr>`; });
    return;
  }
  if (isVer) return cfgVerifiersTab(body);
  // THETIS 7.0.1: IMO number · Name · Country · Established partnerships · Ships in My Fleet (MRV/ETS | FEU) · Attributed to
  const shipsOf = (c, scope) => SHIPS.filter(sh => sh.inFleet !== false && (sh._scopeCompanies || []).some(x => x.mine && x.scope === scope && x.company === c.name)).length;
  const attrHelp = 'Member State to which the company is attributed for the purpose of the EU MRV/ETS (EU Member State of the company registration)';
  body.innerHTML = `<table class="grid cfg-grid cfg-cogrid"><thead>
      <tr><th rowspan="2"></th><th rowspan="2">IMO number</th><th rowspan="2">Name ↑</th><th rowspan="2">Country</th><th rowspan="2">Established partnerships</th>
        <th colspan="2" class="grp">Ships in My Fleet</th><th rowspan="2">Attributed to <span class="as-help" title="${esc(attrHelp)}" aria-label="${esc(attrHelp)}">?</span></th></tr>
      <tr><th>MRV/ETS</th><th>FEU</th></tr></thead>
    <tbody>${companies.length ? companies.slice().sort((a, b) => a.name.localeCompare(b.name)).map(c => `<tr>
      <td><button class="btn split" data-cfg-co="${esc(c.id)}">Actions<i></i></button></td><td>${esc(c.number)}</td><td>${esc(c.name)}</td>
      <td>${esc(c.country)}</td><td>${esc(cfgPartnersOf(c).filter(p => p.status === 'Established').length)}</td>
      <td>${shipsOf(c, 'MrvEts')}</td><td>${shipsOf(c, 'FuelEu')}</td><td>${EU_MEMBER_STATES.includes(c.country) ? `MRV - ${esc(c.country)}` : ''}</td></tr>`).join('')
      : '<tr><td colspan="8">No records found!</td></tr>'}</tbody></table>
    <div class="pager">${pagerHtml(companies.length ? 1 : 0, companies.length ? 1 : 0, !companies.length)}<span class="cfg-count">${companies.length
      ? `Displaying 1 - ${companies.length} of ${companies.length}` : 'No data to display'}</span></div>
    <div class="pagebtns"><button class="btn" id="cfgAddCo"${CFG_CAN_WRITE ? '' : ' disabled'}>Add Company</button></div>`;
  $('#cfgAddCo', body).onclick = () => openCfgCompany();
  // H20: My Companies › Actions › Company › Edit doğrudan o şirketin düzenleme penceresini açar
  if (state.cfgEditCompany) {
    const target = companies.find(x => x.name === state.cfgEditCompany || x.number === state.cfgEditCompany);
    // şirket künyesi henüz girilmemişse (Details pending) düzenleme = künyeyi ekleme penceresi
    state.cfgEditCompany = null;
    setTimeout(() => (target ? openCfgCompany(target) : CFG_CAN_WRITE && openCfgCompany()), 0);
  }
  body.onclick = e => {
    const b = e.target.closest('[data-cfg-co]'); if (!b) return; e.stopPropagation();
    const c = companies.find(x => x.id === b.dataset.cfgCo);
    popup(b, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div><div class="item" data-go="partners">Verifiers partnerships</div>', go => {
      if (go === 'edit') openCfgCompany(c);
      else if (go === 'partners') openCfgCompany(c, 'partners');
      else if (confirm(`Delete company ${c.name}?`)) {
        api.deleteConfigCompany(c.id).then(loadCfgCompanies).then(() => renderConfig('companies')).catch(e => toast((e && e.message) || 'Could not delete the company.'));
      }
    });
  };
}

// Config > Users > Add / Edit User (THETIS): Details + Email Notifications (Filter, tümünü seç, Type, Rational↑)
// Add: bildirim seçilmediyse uyarı → Close → kaydedilir. Edit: doğrudan kaydedilir.
// Doğrulayıcı kullanıcısının seçebileceği e-posta bildirimleri (THETIS "Email Notifications", Verifier)
const CFG_NOTIFICATIONS_VERIFIER = [
  'Any relevant information which System admin may want to share like programed unavailability of the system',
  'Logged company has deleted partnership with verifier',
  'Verifier is informed that Company re-establishes a partnership with a verifier',
  'Verifier is informed that Company requests a partnership to a verifier',
  'Verifier is informed that Company revokes a partnership with a verifier',
  'Verifier is informed that Company selects "Delete" in the MP',
  'Verifier is informed that Company selects "Revalidate" in the MP',
  'Verifier is informed that Company selects "Revise plan" in the MP',
  'Verifier is informed that Company selects "Submit to Verifier" in the MP',
];
const cfgNotifications = () => state.role === 'flagstate' ? CFG_NOTIFICATIONS_FLAG : CURRENT_ME?.workspace === 'Dogrulayici' ? CFG_NOTIFICATIONS_VERIFIER : CFG_NOTIFICATIONS;
// THETIS F04 (Flag State e-posta bildirimleri): şimdilik tek mesaj, Type "Info"
const CFG_NOTIFICATIONS_FLAG = ['Any relevant information which System admin may want to share like programed unavailability of the system'];
const cfgNotificationType = () => state.role === 'flagstate' ? 'Info' : '';
const CFG_NOTIFICATIONS = [
  'Any relevant information which System admin may want to share like programed unavailability of the system',
  'Company is informed that Verifier accepts a partnership request from a company',
  'Company is informed that Verifier re-establishes a partnership with a company',
  'Company is informed that Verifier rejects a partnership request from a company',
  'Company is informed that Verifier revokes a partnership with a company',
  'Company is informed that Verifier selects "Assessed" in the MP',
  'Company is informed that Verifier selects "Submit to Company" in the MP',
  'One year after a MP has been set as verified and company does not acknowledge no changes or does not submit a new version',
  'System Admin changes the active accreditation status from Accredited',
];
// Kurum içi roller (rapor Tablo 40): rolü kurum yöneticisi verir; hazırlayıcı hazırlar, bağlayıcı adımları onaylayıcı atar
const ORG_ROLE_LABEL = { KurumYoneticisi: 'Organisation administrator', Hazirlayici: 'Preparer', Onaylayici: 'Approver', SaltOkuyucu: 'Read only' };
const ASSIGNABLE_ROLES = ['Hazirlayici', 'Onaylayici', 'SaltOkuyucu'];
// hazırlayıcıya rapor / plan ekranında: gönderme ve diğer bağlayıcı adımlar onaylayıcının
const preparerBand = () => CURRENT_ME?.orgRole === 'Hazirlayici'
  ? '<div class="cfg-band info role-band"><b>ℹ Info!</b> You are a preparer: you can prepare the data and the drafts. Submitting and the other binding steps are taken by an approver or the administrator of your organisation.</div>' : '';
function openCfgUser(onSaved, user, availableFlags = [], canManage = false) {
  const edit = Boolean(user);
  const u = user || {};
  const self = edit && !u.created;
  const isFlag = state.role === 'flagstate';
  // kayıtlı kullanıcı ülkenin tüm bayraklarını temsil eder; oluşturulan kullanıcının bayraklarını yalnız kayıtlı kullanıcı değiştirir
  const flagsLocked = self || !canManage;
  const flagSel = new Set(u.flags || []);
  const flagsText = () => [...flagSel].join(', ');
  const fmtTs = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
  const row = (id, label, req, input, side = '') => `<div class="cfg-urow"><label for="${id}">${label}${req ? ' *' : ''}</label><div>${input}</div><div class="cfg-uside">${side}</div></div>`;
  const ro = (label, value, side = '') => `<div class="cfg-urow"><label>${label}</label><div class="cfg-uro">${esc(value)}</div><div class="cfg-uside">${side}</div></div>`;
  const val = v => esc(v || '');
  const selected = new Set(u.notifications || []);
  const m = modal(edit ? 'Edit User' : 'Add a new User', `
    <div class="cfg-head cfg-uhead"><span class="k">Username</span><span class="v" id="cuHUser">${val(u.userName)}</span>
      <span class="k">Name</span><span class="v" id="cuHName">${val(u.name)}</span><span class="k">Entity</span><span class="v">${edit ? cfgEntity() : ''}</span></div>
    <div class="tabs cfg-mtabs"><button class="active" type="button" data-cu-tab="details">Details</button><button type="button" data-cu-tab="notif">Email Notifications</button></div>
    <form id="cfgUserForm" class="cfg-form" data-nosubmit autocomplete="off">
      <div data-cu-pane="details">
        ${edit ? ro('Username', u.userName, self ? '(Self register)' : '(Created)')
          : row('cuUser', 'Username', true, '<input id="cuUser" autocomplete="off">', '(Created)')}
        ${row('cuName', 'Name', true, `<input id="cuName" value="${val(u.name)}">`)}
        ${row('cuPass', 'Password', !edit, '<input id="cuPass" type="password" autocomplete="new-password">',
          edit ? '' : '<label class="l cfg-uchk"><input type="checkbox" checked disabled> Request new password at next login</label>')}
        ${row('cuPass2', 'Retype password', !edit, '<input id="cuPass2" type="password" autocomplete="new-password">')}
        ${ro('Entity', cfgEntity())}${ro('Last login', fmtTs(u.lastLogin))}${ro('Creation date', fmtTs(u.createdAt))}
        ${row('cuExpiry', 'Expiry date', false, `<input id="cuExpiry" type="date" value="${val(u.expiryDate)}"${self ? ' disabled' : ''}>`)}
        ${ro('Status', edit ? u.status : '')}
        ${canManage && !(edit && (u.role === 'KurumYoneticisi' || u.id === CURRENT_ME?.userId))
          ? row('cuRole', 'Role', true, `<select id="cuRole">${ASSIGNABLE_ROLES.map(r => `<option value="${r}"${r === (u.role || 'Hazirlayici') ? ' selected' : ''}>${ORG_ROLE_LABEL[r]}</option>`).join('')}</select>`)
          : ro('Role', ORG_ROLE_LABEL[u.role] || u.role || '')}
        ${row('cuEmail', 'Email', true, `<input id="cuEmail" type="email" value="${val(u.email)}">`)}
        ${row('cuPhone', 'Telephone', true, `<input id="cuPhone" value="${val(u.telephone)}">`)}
        ${row('cuWeb', 'Website', false, `<input id="cuWeb" value="${val(u.website)}">`)}
        ${row('cuAddr', 'Address', true, `<textarea id="cuAddr" rows="3">${val(u.address)}</textarea>`)}
        ${row('cuCity', 'City', true, `<input id="cuCity" value="${val(u.city)}">`)}
        ${isFlag ? `${self && u.confirmedBy ? `<p class="cfg-uconf"><b>${esc(u.name)}</b> has been confirmed to be <b>${esc(CURRENT_ME?.country || '')}</b> representative by ${
            esc(u.confirmedBy.by)} on ${esc(`${fmtDMY(u.confirmedBy.at)} ${new Date(u.confirmedBy.at).toTimeString().slice(0, 5)}`)}</p>` : ''}
          ${ro('Country', CURRENT_ME?.country || '')}
          ${row('cuFlagsBtn', 'Flags', true, `<div class="cu-flags"><button type="button" class="cu-flags-btn" id="cuFlagsBtn"${flagsLocked ? ' disabled' : ''}>${esc(flagsText())}</button>
            <div class="cu-flags-list" id="cuFlagsList" hidden>${availableFlags.map(f => `<label><input type="checkbox" data-cu-flag="${esc(f)}"${flagSel.has(f) ? ' checked' : ''}> ${esc(f)}</label>`).join('')}</div></div>`)}`
        : row('cuCountry', 'Country', true, `<select id="cuCountry"><option value=""></option>${CFG_COUNTRIES.map(n =>
          `<option${n === u.country ? ' selected' : ''}>${n}</option>`).join('')}</select>`)}
      </div>
      <div data-cu-pane="notif" hidden>
        <div class="cfg-nfilter"><label for="cuNFilter">Filter</label><input id="cuNFilter"><button type="button" class="btn" id="cuNSearch">Search</button></div>
        <table class="grid cfg-ngrid cfg-ngrid-narrow"><thead><tr><th><input type="checkbox" id="cuNAll" aria-label="Select all"></th><th>Type</th><th>Rational ↑</th></tr></thead>
          <tbody id="cuNRows"></tbody></table>
        <div class="pager">${pagerHtml(1, 1)}<span class="cfg-count" id="cuNCount"></span></div>
      </div>
      <p class="er-create-error" id="cuErr" role="alert" hidden></p>
    </form>`, '<button type="button" class="btn" id="cuSave">Save</button><button type="button" class="btn" id="cuClose">Close</button>',
    { className: 'cfg-dialog' });
  const el = m.el;
  const v = id => ($('#' + id, el)?.value || '').trim();
  // Email Notifications tablosu
  const order = cfgNotifications().map((t, i) => ({ i, t })).sort((a, b) => a.t.localeCompare(b.t));
  let visible = order;
  const drawN = () => {
    $('#cuNRows', el).innerHTML = visible.length ? visible.map(n => `<tr${selected.has(n.i) ? ' class="sel"' : ''}>
      <td><input type="checkbox" data-cu-notif="${n.i}"${selected.has(n.i) ? ' checked' : ''}></td><td>${cfgNotificationType()}</td>
      <td class="cfg-ellipsis" title="${esc(n.t)}">${esc(n.t)}</td></tr>`).join('') : '<tr><td colspan="3">No records found!</td></tr>';
    $('#cuNAll', el).checked = visible.length > 0 && visible.every(n => selected.has(n.i));
    $('#cuNCount', el).textContent = visible.length ? `Displaying 1 - ${visible.length} of ${visible.length}` : 'No data to display';
  };
  const filterN = () => { const q = v('cuNFilter').toLowerCase(); visible = order.filter(n => !q || n.t.toLowerCase().includes(q)); drawN(); };
  $('#cuNSearch', el).onclick = filterN;
  $('#cuNFilter', el).onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); filterN(); } };
  $('#cuNAll', el).onchange = e => { visible.forEach(n => e.target.checked ? selected.add(n.i) : selected.delete(n.i)); drawN(); };
  $('#cuNRows', el).onchange = e => {
    const c = e.target.closest('[data-cu-notif]'); if (!c) return;
    const i = Number(c.dataset.cuNotif); c.checked ? selected.add(i) : selected.delete(i); drawN();
  };
  drawN();
  if (!edit) $('#cuUser', el).oninput = () => { $('#cuHUser', el).textContent = v('cuUser'); };
  $('#cuName', el).oninput = () => { $('#cuHName', el).textContent = v('cuName'); };
  el.querySelectorAll('[data-cu-tab]').forEach(b => b.onclick = () => {
    el.querySelectorAll('[data-cu-tab]').forEach(x => x.classList.toggle('active', x === b));
    el.querySelectorAll('[data-cu-pane]').forEach(p => { p.hidden = p.dataset.cuPane !== b.dataset.cuTab; });
  });
  $('#cuClose', el).onclick = m.close;
  if (isFlag && !flagsLocked) {
    const list = $('#cuFlagsList', el), btn = $('#cuFlagsBtn', el);
    btn.onclick = e => { e.stopPropagation(); list.hidden = !list.hidden; };
    list.onclick = e => e.stopPropagation();
    list.onchange = e => {
      const c = e.target.closest('[data-cu-flag]'); if (!c) return;
      c.checked ? flagSel.add(c.dataset.cuFlag) : flagSel.delete(c.dataset.cuFlag);
      btn.textContent = flagsText();
    };
    el.addEventListener('click', () => { list.hidden = true; });
  }
  const err = $('#cuErr', el);
  // hata Details sekmesindeki alanlarla ilgili → Details'e geç ki mesaj görünsün
  const fail = msg => { $('[data-cu-tab="details"]', el).click(); err.textContent = msg; err.hidden = false; err.scrollIntoView({ block: 'nearest' }); };
  const payload = () => ({ fullName: v('cuName'), password: $('#cuPass', el).value || undefined, email: v('cuEmail'),
    telephone: v('cuPhone'), address: v('cuAddr'), city: v('cuCity'), country: isFlag ? CURRENT_ME?.country || '' : v('cuCountry'), website: v('cuWeb') || undefined,
    expiryDate: v('cuExpiry') || undefined, notifications: [...selected].sort((a, b) => a - b), ...(isFlag && !flagsLocked ? { flags: [...flagSel] } : {}),
    ...($('#cuRole', el) ? { role: v('cuRole') } : {}) });
  const save = async () => {
    try {
      if (edit) await api.updateConfigUser(u.id, payload());
      else await api.addConfigUser({ userName: v('cuUser'), ...payload() });
      m.close(); onSaved();
    } catch (e) { fail(e.message || 'Could not save the user.'); }
  };
  $('#cuSave', el).onclick = () => {
    err.hidden = true;
    const need = [...(edit ? [] : [['cuUser', 'Username'], ['cuPass', 'Password'], ['cuPass2', 'Retype password']]), ['cuName', 'Name'],
      ['cuEmail', 'Email'], ['cuPhone', 'Telephone'], ['cuAddr', 'Address'], ['cuCity', 'City'], ...(isFlag ? [] : [['cuCountry', 'Country']])];
    const miss = need.filter(([id]) => !v(id)).map(([, l]) => l);
    if (isFlag && !flagsLocked && !flagSel.size) miss.push('Flags');
    if (miss.length) return fail('Please fill in the mandatory fields: ' + miss.join(', '));
    if ($('#cuPass', el).value !== $('#cuPass2', el).value) return fail('Passwords do not match.');
    if (edit || selected.size) return save();
    // THETIS F03 "Warning message": turuncu üçgen ikon, ortalanmış Close
    const w = modal('Warning message', `<div class="cfg-warn-msg"><svg class="cfg-warn-ico" viewBox="0 0 28 26" aria-hidden="true">
        <path d="M14 2L26.5 24H1.5z" fill="#fff4d6" stroke="#e0a526" stroke-width="1.6" stroke-linejoin="round"/>
        <path d="M14 9.5v7.5M14 19.6v1.2" stroke="#d9951a" stroke-width="2" stroke-linecap="round"/></svg>
      <p>No message is selected to be sent by email to "${esc(v('cuName'))}". In case you want the user to receive messages by email,
      please consult the Email Notification tab for further configuration.</p></div>`,
      '<button type="button" class="btn" id="cuWarnClose">Close</button>', { stacked: true, className: 'annual-fill-dialog cfg-warn-dialog' });
    const done = () => { w.close(); save(); };
    $('#cuWarnClose', w.el).onclick = done;
    $('.modal-x', w.el).onclick = done;
  };
  (edit ? $('#cuName', el) : $('#cuUser', el)).focus();
}

// ---- Verifiers partnerships (THETIS): şirket doğrulayıcı arar → Verifier details → Request partnership → Confirm → Pending
//      → doğrulayıcı Config'te kabul eder → şirkete "has accepted your partnership request" bandı. Kayıtlar sunucuda. ----
const CFG_VERIFIER_DIRECTORY = [
  // number, name, address, city, country, accreditation, ppb, registeredBy, accNumber, nab
  ['54125', 'VH Veritas Portugal', 'Av. da Liberdade 423, 2 Esq Lisboa', 'Lisbon', 'Portugal', 'Accredited', 'Europa', 'Vitor Helm', '4435DDF', 'Portuguese National Accreditation Body'],
  ['50311', 'DNV', 'Veritasveien 1', 'Høvik', 'Norway', 'Accredited', 'Europe', '', 'NA-0311', 'Norwegian Accreditation'],
  ['50422', 'Bureau Veritas Marine & Offshore', '8 Cours du Triangle', 'Paris', 'France', 'Accredited', 'Europe', '', 'FR-4-0422', 'COFRAC'],
  ['50533', 'Türk Loydu Uygunluk Değerlendirme Hizmetleri A.Ş.', 'Tersaneler Cad. 26, Tuzla', 'Istanbul', 'Türkiye', 'Accredited', 'Europe', '', 'AB-0533-D', 'TÜRKAK'],
  ['50644', 'Lloyd\'s Register EMEA', '71 Fenchurch Street', 'London', 'United Kingdom', 'Pending', 'Europe', '', '', 'UKAS'],
  ['50755', 'RINA Services S.p.A.', 'Via Corsica 12', 'Genoa', 'Italy', 'Accredited', 'Europe', '', 'IT-0755', 'ACCREDIA'],
  ['50866', 'Hellenic Verification Services', 'Akti Miaouli 85', 'Piraeus', 'Greece', 'Not accredited', 'Europe', '', '', ''],
];
let PARTNERSHIPS = null;   // sunucudan: şirket → kendi istekleri, doğrulayıcı → kendisine gelenler
async function loadPartnerships() {
  try { PARTNERSHIPS = await api.partnerships(); } catch (e) { PARTNERSHIPS = PARTNERSHIPS || []; }
  return PARTNERSHIPS;
}
const cfgPartnersOf = c => (PARTNERSHIPS || []).filter(p => p.companyRef === String(c.id));
const PARTNER_STATUS = { Pending: 'Pending', Established: 'Established', Rejected: 'Rejected', Terminated: 'Terminated', Cancelled: 'Cancelled', Revoked: 'Revoked' };

// Bilgi bandı (My Fleet + Config): kurulmuş + kapatılmamış ortaklık → "has accepted…"; hiç kurulmuş yok → "No verifier partnership…"
// THETIS: şirkete "Ship X VR on ER YYYY Satisfactory. DoC is available" (× → Dismiss message)
function docBandHtml() {
  const out = [];
  for (const sh of SHIPS) for (const r of sh._ers || []) {
    if (r.vrStatus !== 'Satisfactory' || r.docStatus !== 'Valid') continue;
    const k = `doc:${r.id}:${r.vrVersion}`;
    let hidden = null; try { hidden = localStorage.getItem('vrNotice:' + k); } catch (e) { /* yok */ }
    if (!hidden) out.push(`<div class="cfg-band info cfg-band-x"><b>ℹ Info!</b> Ship ${esc(sh.name)} VR on ER ${esc(r.period)} Satisfactory. DoC is available
      <button type="button" class="cfg-band-close" data-docdismiss="${esc(k)}" aria-label="Close">×</button></div>`);
  }
  return out.join('');
}
function partnerBandHtml() {
  const list = PARTNERSHIPS || [];
  const fresh = list.find(p => p.status === 'Established' && !p.noticeDismissed);
  if (fresh) return `<div class="cfg-band info cfg-band-x"><b>ℹ Info!</b> Verifier ${esc(fresh.name)} has accepted your partnership request.
    You can now add ships to your fleet and associate the Verifier to each relevant ship.<button type="button" class="cfg-band-close" data-pdismiss="${esc(fresh.id)}" aria-label="Close">×</button></div>`;
  if (list.some(p => p.status === 'Established')) return '';
  // H31: sona ermiş ortaklık varsa "hiç kurulmadı" denmez; ne olduğu söylenir
  const ended = list.find(p => p.status === 'Revoked') || list.find(p => p.status === 'Terminated');
  if (ended) return `<div class="cfg-band warn"><b>⚠ Warning!</b> ${ended.status === 'Revoked'
    ? `Verifier ${esc(ended.name)} has revoked the partnership with your company.` : `The partnership with verifier ${esc(ended.name)} has been terminated.`}
    There is no active verifier partnership. Please establish a partnership to associate a verifier to your ships.</div>`;
  return '<div class="cfg-band info"><b>ℹ Info!</b> No verifier partnership has yet been configured</div>';
}
// THETIS C02 (şirket ilk giriş): şirket bilgileri girilmeden My Fleet'te uyarı; Add Ship, şirket bilgileri + kurulmuş
// doğrulayıcı ortaklığı olmadan kapalı
const COMPANY_PENDING_BAND = '<div class="cfg-band warn"><b>⚠ Warning!</b> Details of the Company are still pending. Please configure company details in the Config menu</div>';
const addShipBlocked = () => CURRENT_ME?.workspace === 'Sirket'
  && (!cfgCompanies().length || !(PARTNERSHIPS || []).some(p => p.status === 'Established'));
function cfgPartnerBand() {
  if (CURRENT_ME?.workspace === 'Dogrulayici' && !CURRENT_ME.detailsPending && !CURRENT_ME.accreditationPending)
    return `<div id="cfgPartnerBand">${PARTNERSHIPS ? verifierRequestBandHtml() : ''}</div>`;
  if (CURRENT_ME?.workspace === 'Dogrulayici' && CURRENT_ME.detailsPending)
    return '<div class="cfg-band warn"><b>⚠ Warning!</b> Details of the Verifier company are still pending. Please configure Verifier company details in the Config menu</div>';
  if (CURRENT_ME?.workspace === 'Dogrulayici' && CURRENT_ME.accreditationPending)
    return '<div class="cfg-band info"><b>ℹ Info!</b> Accreditation has not yet been configured</div>';
  if (CURRENT_ME?.workspace !== 'Sirket') return '';
  if (!cfgCompanies().length) return COMPANY_PENDING_BAND;
  return `<div id="cfgPartnerBand">${PARTNERSHIPS ? partnerBandHtml() : ''}</div>`;
}
// THETIS: "Company X has requested a partnership agreement to <Verifier>. Please follow-up as appropriate" (× ile gizlenir)
const vrDismissKey = id => 'vrNotice:' + id;
// THETIS metni: "Ship X Emission Report 2017 Submitted to verifier" · "Ship X FEU Report 2025 is Submitted to verifier"
const erSubmittedText = (name, r) => r.regime === 'FuelEu'
  ? `Ship ${esc(name)} FEU Report ${esc(r.period)} is Submitted to verifier` : `Ship ${esc(name)} Emission Report ${esc(r.period)} Submitted to verifier`;
function verifierRequestBandHtml() {
  const hidden = k => { try { return localStorage.getItem(vrDismissKey(k)); } catch (e) { return null; } };
  const band = (k, text) => `<div class="cfg-band info cfg-band-x"><input type="checkbox" class="band-chk" aria-label="Select message"><b>ℹ Info!</b> ${text}
      <button type="button" class="cfg-band-close" data-vrdismiss="${esc(k)}" aria-label="Close">×</button></div>`;
  const partners = (PARTNERSHIPS || []).filter(p => p.status === 'Pending' && !hidden(p.id))
    .map(p => band(p.id, `Company ${esc(p.companyName)} has requested a partnership agreement to ${esc(p.name)}. Please follow-up as appropriate`));
  // THETIS: "Ship X Monitoring Plan Submitted to Verifier" — doğrulayıcıdan işlem bekleyen planlar
  const plans = [];
  for (const sh of SHIPS) for (const [rg, pl] of Object.entries(sh._mpPlans || {})) {
    if (!pl || pl.status !== 'Dogrulayicida') continue;
    const k = `mp:${pl.id}:${pl.version}`;
    if (!hidden(k)) plans.push(band(k, `Ship ${esc(sh.name)} ${rg === 'FuelEu' ? 'Fuel EU ' : ''}Monitoring Plan Submitted to Verifier`));
  }
  // THETIS: "Ship X Emission Report 2017 Submitted to verifier"
  const reports = [];
  for (const sh of SHIPS) for (const r of [...(sh._ers || []), ...(sh._feus || [])]) {
    if (r.status !== 'Gonderildi') continue;
    const k = `er:${r.id}:${r.revision ?? ''}`;
    if (!hidden(k)) reports.push(band(k, erSubmittedText(sh.name, r)));
  }
  return [...partners, ...plans, ...reports].join('');
}
async function fillPartnerBand() {
  if (CURRENT_ME?.workspace === 'Dogrulayici') {
    await loadPartnerships();
    const box = document.getElementById('cfgPartnerBand'); if (!box) return;
    box.innerHTML = verifierRequestBandHtml();
    // × → THETIS "Dismiss message" onayı
    box.onclick = e => {
      const b = e.target.closest('[data-vrdismiss]'); if (!b) return;
      const w = modal('Dismiss message', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
        <p>Once a message is dismissed you will no longer have access to it. Please confirm the dismissal of this message.</p></div>`,
        '<button type="button" class="btn" id="vdYes">Confirm</button><button type="button" class="btn" id="vdNo">Close</button>',
        { stacked: true, className: 'annual-fill-dialog' });
      $('#vdNo', w.el).onclick = w.close;
      $('#vdYes', w.el).onclick = () => {
        try { localStorage.setItem(vrDismissKey(b.dataset.vrdismiss), '1'); } catch (err) { /* yok say */ }
        w.close(); box.innerHTML = verifierRequestBandHtml();
      };
    };
    return;
  }
  if (CURRENT_ME?.workspace !== 'Sirket') return;
  await loadPartnerships();
  const add = document.getElementById('addShip');
  if (add) add.disabled = addShipBlocked();
  const box = document.getElementById('cfgPartnerBand');
  if (!box) return;
  box.innerHTML = docBandHtml() + partnerBandHtml();
  // × → "Dismiss message" onayı (THETIS): onaylanınca mesaj bir daha gösterilmez
  box.onclick = e => {
    const d = e.target.closest('[data-docdismiss]');
    if (d) {
      const w = modal('Dismiss message', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
        <p>Once a message is dismissed you will no longer have access to it. Please confirm the dismissal of this message.</p></div>`,
        '<button type="button" class="btn" id="ddYes">Confirm</button><button type="button" class="btn" id="ddNo">Close</button>', { stacked: true, className: 'annual-fill-dialog' });
      $('#ddNo', w.el).onclick = w.close;
      $('#ddYes', w.el).onclick = () => { try { localStorage.setItem('vrNotice:' + d.dataset.docdismiss, '1'); } catch (err) { /* yok */ } w.close(); box.innerHTML = docBandHtml() + partnerBandHtml(); };
      return;
    }
    const b = e.target.closest('[data-pdismiss]'); if (!b) return;
    const w = modal('Dismiss message', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
      <p>Once a message is dismissed you will no longer have access to it. Please confirm the dismissal of this message.</p></div>`,
      '<button type="button" class="btn" id="pdYes">Confirm</button><button type="button" class="btn" id="pdNo">Close</button>',
      { stacked: true, className: 'annual-fill-dialog' });
    $('#pdNo', w.el).onclick = w.close;
    $('#pdYes', w.el).onclick = async () => {
      try { await api.dismissPartnershipNotice(b.dataset.pdismiss); } catch (err) { toast(err.message || 'Could not dismiss the message.'); return; }
      const p = (PARTNERSHIPS || []).find(x => x.id === b.dataset.pdismiss); if (p) p.noticeDismissed = true;
      w.close(); box.innerHTML = docBandHtml() + partnerBandHtml();
    };
  };
}
// Belgeler (Config › Companies / Verifiers › Documents) sunucuda: listele · yükle · indir · sil
async function drawServerDocs(box, ownerType, owner, canWrite) {
  box.innerHTML = '<p role="status">Loading…</p>';
  let docs = [];
  try { docs = (await api.documents(ownerType, owner)).documents || []; } catch (e) { box.innerHTML = `<p role="alert">${esc((e && e.message) || 'The documents could not be loaded.')}</p>`; return; }
  if (!box.isConnected) return;
  box.innerHTML = `<table class="grid cfg-grid"><thead><tr><th></th><th>Document</th><th>Upload date</th><th>Uploaded by</th></tr></thead>
    <tbody>${docs.length ? docs.map(d => `<tr><td>${canWrite ? `<button type="button" class="btn" data-sdoc-del="${esc(d.id)}">Delete</button>` : ''}</td>
      <td><a href="/api/documents/${esc(d.id)}" download="${esc(d.name)}">${esc(d.name)}</a></td><td>${esc(fmtDMY(d.at))}</td><td>${esc(d.by)}</td></tr>`).join('')
      : '<tr><td colspan="4">No records found!</td></tr>'}</tbody></table>
    ${canWrite ? '<div class="pagebtns"><button type="button" class="btn" data-sdoc-up>Upload document</button><input type="file" data-sdoc-file accept=".pdf,.png,.jpg,.jpeg,.gif,.docx,.xlsx,.odt,.ods,.doc,.xls,.csv,.txt,.xml" hidden></div>' : ''}`;
  const up = box.querySelector('[data-sdoc-up]'), fi = box.querySelector('[data-sdoc-file]');
  if (up) {
    up.onclick = () => fi.click();
    fi.onchange = async () => {
      const f = fi.files[0]; if (!f) return;
      if (f.size > 10 * 1024 * 1024) { toast('The document is too large (maximum 10 MB).'); return; }
      up.disabled = true;
      try { await api.uploadDocument(ownerType, owner, f); } catch (e) { toast((e && e.message) || 'The document could not be uploaded.'); }
      drawServerDocs(box, ownerType, owner, canWrite);
    };
  }
  box.querySelectorAll('[data-sdoc-del]').forEach(b => b.onclick = async () => {
    if (!confirm('Delete this document?')) return;
    try { await api.deleteDocument(b.dataset.sdocDel); } catch (e) { toast((e && e.message) || 'The document could not be deleted.'); }
    drawServerDocs(box, ownerType, owner, canWrite);
  });
}
// Partnership ›  alt menüsü: bekleyen → Cancel request, kurulmuş → Terminate partnership
const partnershipSubmenu = r => {
  const live = r.status === 'Pending' || r.status === 'Established';
  const label = r.status === 'Pending' ? 'Cancel request' : 'Terminate partnership';
  return `<div class="menu sub"><div class="item${live ? '' : ' disabled'}" data-go="end">${label}</div></div>`;
};
function cfgEndPartnership(r, done) {
  if (r.status !== 'Pending' && r.status !== 'Established') return;
  const pending = r.status === 'Pending';
  const w = modal('Confirmation message', `<div class="annual-fill-message"><span class="annual-fill-icon" aria-hidden="true">i</span>
    <p>${pending ? `The partnership request to Verifier ${esc(r.name)} will be cancelled.`
      : `The partnership with Verifier ${esc(r.name)} will be terminated. The verifier will no longer be able to be associated to ships of ${esc(r.companyName)}.`}
    Do you want to continue?</p></div>`,
    '<button type="button" class="btn" id="pcYes">Confirm</button><button type="button" class="btn" id="pcNo">Close</button>',
    { stacked: true, className: 'annual-fill-dialog' });
  $('#pcNo', w.el).onclick = w.close;
  $('#pcYes', w.el).onclick = async () => {
    try { await api.cancelPartnership(r.id); w.close(); toast(pending ? 'Partnership request cancelled' : 'Partnership terminated'); done(); }
    catch (err) { toast(err.message || 'Could not update the partnership.'); }
  };
}
// Actions › View → "Verifier partnership details": özet + Observation (Edit) + Partnership history + Partnership ▾
async function cfgPartnershipDetails(id, onChange) {
  let p;
  try { p = await api.partnership(id); } catch (err) { toast(err.message || 'Could not load the partnership.'); return; }
  const canEdit = CURRENT_ME?.orgRole !== 'SaltOkuyucu';
  const fmtAt = v => v ? `${fmtDMY(v)}<br>${new Date(v).toTimeString().slice(0, 5)}` : '';
  const hist = p.history || [];
  const w = modal('Verifier partnership details', `<div class="cfg-pd">
      <div class="cfg-pd-grid">
        ${field('Number', p.companyNumber || p.number)}${field('Accreditation number', p.accreditationNumber)}
        ${field('Name', p.companyName)}${field('Name of NAB', p.nab)}
        ${field('Country', p.companyCountry || p.country)}${field('Partnership', PARTNER_STATUS[p.status] || p.status)}
      </div>
      <div class="cfg-pd-obs"><span>Observation</span><div id="pdObs">${esc(p.observation || '')}</div></div>
      <button type="button" class="btn" id="pdEdit"${canEdit ? '' : ' disabled'}>Edit</button>
      <div class="section-title">Partnership history</div>
      <table class="grid cfg-grid cfg-hgrid"><thead><tr><th>Date</th><th>User</th><th>Entity</th><th>Action</th><th>Partnership</th><th>Observation</th></tr></thead>
        <tbody>${hist.length ? hist.map(h => `<tr><td>${fmtAt(h.at)}</td><td>${esc(h.user)}</td><td>${esc(h.entity)}</td><td>${esc(h.action)}</td>
          <td>${esc(PARTNER_STATUS[h.status] || h.status)}</td><td class="cfg-ellipsis" title="${esc(h.observation)}">${esc(h.observation)}</td></tr>`).join('')
          : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(hist.length ? 1 : 0, hist.length ? 1 : 0, !hist.length)}<span class="cfg-count">${hist.length
        ? `Displaying 1 - ${hist.length} of ${hist.length}` : 'No data to display'}</span></div></div>`,
    `<button type="button" class="btn split" id="pdMenu"${canEdit && CURRENT_ME?.workspace === 'Sirket' ? '' : ' disabled'}>Partnership<i></i></button>
     <button type="button" class="btn" id="pdClose">Close</button>`,
    { stacked: true, className: 'cfg-pd-dialog' });
  const refresh = () => { w.close(); onChange(); cfgPartnershipDetails(id, onChange); };
  $('#pdClose', w.el).onclick = w.close;
  $('#pdMenu', w.el).onclick = e => {
    e.stopPropagation();
    const live = p.status === 'Pending' || p.status === 'Established';
    popup(e.currentTarget, `<div class="item${live ? '' : ' disabled'}" data-go="end">${p.status === 'Pending' ? 'Cancel request' : 'Terminate partnership'}</div>`,
      () => cfgEndPartnership(p, refresh));
  };
  $('#pdEdit', w.el).onclick = () => {
    if (!canEdit) return;
    const ew = modal('Observation', `<textarea id="pdObsIn" rows="5" maxlength="1000" class="cfg-obs-input">${esc(p.observation || '')}</textarea>`,
      '<button type="button" class="btn" id="pdObsSave">Save</button><button type="button" class="btn" id="pdObsClose">Close</button>',
      { stacked: true, className: 'annual-fill-dialog' });
    $('#pdObsClose', ew.el).onclick = ew.close;
    $('#pdObsSave', ew.el).onclick = async () => {
      try { await api.setPartnershipObservation(id, $('#pdObsIn', ew.el).value); ew.close(); toast('Observation saved'); refresh(); }
      catch (err) { toast(err.message || 'Could not save the observation.'); }
    };
    $('#pdObsIn', ew.el).focus();
  };
}
async function cfgDrawPartners(el, c) {
  const box = $('[data-cc-pane="partners"]', el);
  await loadPartnerships();
  let auth = [];
  try { auth = (await api.authorizedVerifiers()).verifiers || []; } catch (e) { /* yok */ }
  if (!box.isConnected) return;
  const accText = r => {
    const v = auth.find(x => x.id === r.verifierId);
    if (!v) return esc(r.accreditation || '');
    const word = v.accreditation === 'Pending' ? 'Pending' : 'Accredited';
    return [(v.regimes || []).some(x => x === 'Mrv' || x === 'Ets') && `${word} for MRV/ETS`, (v.regimes || []).includes('FuelEu') && `${word} for FEU`]
      .filter(Boolean).map(esc).join('<br>') || esc(r.accreditation || '');
  };
  const rows = cfgPartnersOf(c);
  box.innerHTML = `<table class="grid cfg-grid cfg-pgrid"><thead><tr><th></th><th>Number</th><th>Name</th><th>Country</th><th>Partnership</th><th>Accreditation status</th></tr></thead>
    <tbody>${rows.length ? rows.map((r, i) => `<tr><td><button type="button" class="btn split" data-cc-prow="${i}">Actions<i></i></button></td>
      <td>${esc(r.number)}</td><td class="cfg-ellipsis" title="${esc(r.name)}">${esc(r.name)}</td><td>${esc(r.country)}</td>
      <td>${esc(PARTNER_STATUS[r.status] || r.status)}</td><td>${accText(r)}</td></tr>`).join('') : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>
    <div class="pager">${pagerHtml(rows.length ? 1 : 0, rows.length ? 1 : 0, !rows.length)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a>
      <span class="cfg-count">${rows.length ? `Displaying 1 - ${rows.length} of ${rows.length}` : 'No data to display'}</span></div>
    <div class="pagebtns"><button type="button" class="btn" id="ccAddVerifier">Add verifier</button></div>`;
  $('#ccAddVerifier', box).onclick = () => cfgAddVerifier(el, c);
  const redraw = () => cfgDrawPartners(el, c);
  box.onclick = e => {
    const b = e.target.closest('[data-cc-prow]'); if (!b) return; e.stopPropagation();
    const r = rows[Number(b.dataset.ccProw)];
    popup(b, `<div class="item" data-go="view">View</div><div class="item">Partnership <span>›</span>${partnershipSubmenu(r)}</div>`, go => {
      if (go === 'view') cfgPartnershipDetails(r.id, redraw);
      else if (go === 'end') cfgEndPartnership(r, redraw);
    });
  };
}
// Verifier details (THETIS) → Request partnership → Confirmation message → Confirm → Pending
function cfgVerifierDetails(d, c, onDone) {
  const taken = cfgPartnersOf(c).some(p => p.number === d.number && (p.status === 'Pending' || p.status === 'Established'));
  const created = Boolean(CURRENT_ME?.createdUser);
  const canAsk = (d.accreditation === 'Accredited' || d.accreditation === 'Pending') && !taken && !created;
  const w = modal('Verifier details', `<div class="cfg-vdetails">
      ${[['Number', d.number], ['Name', d.name], ['Country', d.country], ['Principal place of business', d.ppb], ['Address', d.address],
        ['Registered by', d.registeredBy], ['Accreditation status', d.accreditation], ['Accreditation number', d.accNumber], ['NAB', d.nab]]
        .map(([k, v]) => `<div class="cfg-vd-row"><span>${k}</span><b>${esc(v || '')}</b></div>`).join('')}
      ${canAsk ? '' : `<p class="cfg-note">${created ? 'Only self-registered users can establish partnerships with verifiers.'
        : taken ? 'A partnership with this verifier already exists for this company.'
        : 'To establish a partnership, Verifier accreditation status has to be Accredited or Pending.'}</p>`}</div>`,
    `<button type="button" class="btn" id="vdAsk"${canAsk ? '' : ' disabled'}>Request partnership</button><button type="button" class="btn" id="vdClose">Close</button>`,
    { stacked: true, className: 'cfg-vd-dialog' });
  $('#vdClose', w.el).onclick = w.close;
  $('#vdAsk', w.el).onclick = () => {
    if (!canAsk) return;
    const cm = modal('Confirmation message', `<div class="annual-fill-message"><span class="annual-fill-icon" aria-hidden="true">i</span>
      <div><p>An email will be sent to Verifier ${esc(d.name)} requesting to establish a partnership to become verifier of ships of the ${esc(c.name)}</p>
      <p>Selecting ships for which the company will be responsible can only be done once the partnership has been accepted by the verifier.</p>
      <p>In case support is needed, please contact the MRV-TR support team through the email ${supportMail()}</p></div></div>`,
      '<button type="button" class="btn" id="pcConfirm">Confirm</button><button type="button" class="btn" id="pcClose">Close</button>',
      { stacked: true, className: 'annual-fill-dialog' });
    $('#pcClose', cm.el).onclick = cm.close;
    $('#pcConfirm', cm.el).onclick = async () => {
      const btn = $('#pcConfirm', cm.el); btn.disabled = true;
      try {
        await api.requestPartnership({ companyRef: String(c.id), companyNumber: c.number, companyName: c.name, companyCountry: c.country,
          verifierNumber: d.number, verifierName: d.name, verifierCountry: d.country, accreditation: d.accreditation,
          accreditationNumber: d.accNumber, nab: d.nab, verifierId: d.id || null,
          companyNature: c.nature || '', companyAddress: c.address || '', companyPpb: c.ppb || '' });
        cm.close(); w.close(); onDone();
      } catch (err) { btn.disabled = false; toast(err.message || 'Could not send the partnership request.'); }
    };
  };
}
async function cfgAddVerifier(el, c) {
  // B15: yalnız sistemde kayıtlı doğrulayıcılar (örnek liste yok — kimsenin kabul edemeyeceği istek gönderilmez)
  let directory = [];
  try {   // sistemde kayıtlı (yetkili) doğrulayıcı kuruluşlar — bunların kabulü gerçek doğrulayıcı kullanıcısından gelir
    const real = (await api.authorizedVerifiers()).verifiers || [];
    // künye doğrulayıcının kendi kaydından (Number, adres, ülke, akreditasyon, NAB, Registered by)
    real.forEach(v => { if (!directory.some(d => d.name === v.name))
      directory.push({ number: v.number || '', name: v.name, address: v.address || '', city: v.city || '', country: v.country || '',
        accreditation: v.accreditation || '', ppb: v.principalPlace || '', registeredBy: v.registeredBy || '', accNumber: v.accreditationNumber || '',
        nab: v.nab || '', id: v.id }); });
  } catch (e) { /* liste boş kalır */ }
  const w = modal('Add verifier', `<div class="cfg-vsearch"><label for="cvQ">Verifier</label><input id="cvQ"><button type="button" class="btn" id="cvGo">Search</button></div>
    <table class="grid cfg-grid cfg-vgrid"><thead><tr><th></th><th>Number ↑</th><th>Name</th><th>Address</th><th>City</th><th>Country</th><th>Accreditation<br>status</th></tr></thead>
      <tbody id="cvRows"><tr><td colspan="7"></td></tr></tbody></table>
    <div class="pager" id="cvPager"></div>
    <p class="cfg-note" id="cvNote" hidden>Please contact verifier if not listed or not accredited to confirm its accreditation status.</p>`,
    '<button type="button" class="btn" id="cvClose">Close</button>', { stacked: true, className: 'cfg-dialog' });
  const wel = w.el;
  let found = [];
  const draw = searched => {
    $('#cvRows', wel).innerHTML = found.length ? found.map((d, i) => `<tr><td><button type="button" class="btn split" data-cv="${i}">Actions<i></i></button></td>
      <td>${esc(d.number)}</td><td class="cfg-ellipsis" title="${esc(d.name)}">${esc(d.name)}</td><td class="cfg-ellipsis" title="${esc(d.address)}">${esc(d.address)}</td>
      <td>${esc(d.city)}</td><td>${esc(d.country)}</td><td>${esc(d.accreditation)}</td></tr>`).join('')
      : `<tr><td colspan="7">${searched ? 'No records found!' : ''}</td></tr>`;
    $('#cvPager', wel).innerHTML = `${pagerHtml(found.length ? 1 : 0, found.length ? 1 : 0, !found.length)}<span class="cfg-count">${found.length
      ? `Displaying 1 - ${found.length} of ${found.length}` : 'No data to display'}</span>`;
    $('#cvNote', wel).hidden = !searched;
  };
  const search = () => {
    const q = $('#cvQ', wel).value.trim().toLowerCase();
    found = q ? directory.filter(d => d.name.toLowerCase().includes(q) || d.number.includes(q)).sort((a, b) => a.number.localeCompare(b.number)) : [];
    draw(true);
  };
  draw(false);
  $('#cvGo', wel).onclick = search;
  $('#cvQ', wel).onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); search(); } };
  $('#cvClose', wel).onclick = w.close;
  $('#cvRows', wel).onclick = e => {
    const b = e.target.closest('[data-cv]'); if (!b) return; e.stopPropagation();
    // THETIS: Actions › View → Verifier details
    popup(b, '<div class="item" data-go="view">View</div>',
      () => cfgVerifierDetails(found[Number(b.dataset.cv)], c, () => { w.close(); cfgDrawPartners(el, c); }));
  };
  $('#cvQ', wel).focus();
}

// Doğrulayıcı Config: kendisine gelen ortaklık istekleri → Accept / Reject
// H35: idare kullanıcısının kurumu "Company" görünmez
const cfgEntity = () => state.role === 'flagstate' ? 'Flag' : CURRENT_ME?.workspace === 'Dogrulayici' ? 'Verifier'
  : CURRENT_ME?.workspace === 'YetkiliIdare' ? 'Administering Authority' : CURRENT_ME?.workspace === 'SistemYonetimi' ? 'System Administrator' : 'Company';
// Config > Verifiers (THETIS): doğrulayıcı kurum künyesi — Number, Name, Country, Companies partnerships, Ships under assessment, Accredited by EU NAB
async function cfgVerifiersTab(body) {
  body.innerHTML = '<p role="status">Loading…</p>';
  let r;
  try { r = await api.configVerifiers(); }
  catch (e) { body.innerHTML = `<p role="alert">${esc((e && e.message) || 'The verifiers could not be loaded.')}</p>`; return; }
  if (!body.isConnected) return;
  const list = r.verifiers || [];
  body.innerHTML = `<table class="grid cfg-grid cfg-vergrid"><thead><tr><th></th><th>Number</th><th>Name ↑</th><th>Country</th>
      <th>Companies partnerships</th><th>Ships under assessment</th><th>Accredited by EU NAB</th></tr></thead>
    <tbody>${list.length ? list.map((v, i) => `<tr><td><button class="btn split" data-cfg-ver="${i}">Actions<i></i></button></td>
      <td>${esc(v.number || '')}</td><td>${esc(v.name)}</td><td>${esc(v.country || '')}</td><td>${v.companiesPartnerships}</td>
      <td>${v.shipsUnderAssessment}</td><td>${v.accredited ? '<span class="acc-ok" aria-label="Yes">✔</span>' : ''}</td></tr>`).join('') : '<tr><td colspan="7">No records found!</td></tr>'}</tbody></table>
    <div class="pager">${pagerHtml(list.length ? 1 : 0, list.length ? 1 : 0, !list.length)}<span class="cfg-count">${list.length
      ? `Displaying 1 - ${list.length} of ${list.length}` : 'No data to display'}</span></div>
    ${r.canEdit ? '<div class="pagebtns"><button class="btn" id="cfgAddVer">Add Verifier</button></div>' : ''}`;
  const saved = async () => { const me = await api.me(); if (me) CURRENT_ME = me; renderConfig('verifiers'); };
  if ($('#cfgAddVer', body)) $('#cfgAddVer', body).onclick = () => openCfgVerifier(null, saved);
  body.onclick = e => {
    const b = e.target.closest('[data-cfg-ver]'); if (!b) return; e.stopPropagation();
    const v = list[Number(b.dataset.cfgVer)];
    popup(b, `<div class="item${r.canEdit ? '' : ' disabled'}" data-go="edit">Edit</div>`, () => { if (r.canEdit) openCfgVerifier(v, saved); });
  };
}
// "Add a new Verifier": Details (Number, Name, Address, City, Country, Principal place of business, Logo) · Accreditations · Companies partnerships · Documents
function openCfgVerifier(existing, onSaved) {
  const v = existing || {};
  let logo = v.logo || null, logoName = v.logo ? 'Logo' : '';
  const row = (id, label, req, input) => `<div class="cfg-row"><label for="${id}">${label}${req ? ' *' : ''}</label><div>${input}</div></div>`;
  const inp = (id, val, extra = '') => `<input id="${id}" value="${esc(val || '')}"${extra}>`;
  const m = modal(existing ? 'Edit Verifier' : 'Add a new Verifier', `
    <div class="cfg-head">${field('Verifier name', existing ? v.name : '')}${field('Accreditation body', v.accreditationBody || '')}
      ${field('Registered by', existing ? v.registeredBy || '' : '')}${field('Verifier ID', '')}</div>
    <div class="tabs cfg-mtabs"><button class="active" type="button" data-cv-tab="details">Details</button>
      ${[['accr', 'Accreditations'], ['partners', 'Companies partnerships'], ['docs', 'Documents']].map(([k, l]) =>
        `<button type="button" data-cv-tab="${k}"${existing ? '' : ' disabled'}>${l}</button>`).join('')}</div>
    <div data-cv-pane="accr" hidden></div><div data-cv-pane="partners" hidden></div><div data-cv-pane="docs" hidden></div>
    <form id="cfgVerForm" class="cfg-form" data-cv-pane="details" data-nosubmit>
      ${row('cvNumber', 'Number', false, inp('cvNumber', v.number, ' maxlength="20"'))}
      ${row('cvName', 'Name', true, inp('cvName', v.name, ' maxlength="200"'))}
      ${row('cvAddress', 'Address', true, `<textarea id="cvAddress" rows="3" maxlength="500">${esc(v.address || '')}</textarea>`)}
      ${row('cvCity', 'City', true, inp('cvCity', v.city, ' maxlength="200"'))}
      ${row('cvCountry', 'Country', true, `<select id="cvCountry"><option value=""></option>${CFG_COUNTRIES.map(n => `<option${n === v.country ? ' selected' : ''}>${esc(n)}</option>`).join('')}</select>`)}
      ${row('cvPpb', 'Principal place of business', true, inp('cvPpb', v.principalPlaceOfBusiness, ' maxlength="200"'))}
      ${row('cvLogo', 'Logo', false, '<div class="cfg-logo" id="cvLogoBox"></div>')}
      <p class="er-create-error" id="cvErr" role="alert" hidden></p>
    </form>`, '<button type="button" class="btn" id="cvSave">Save</button><button type="button" class="btn" id="cvClose">Close</button>',
    { className: 'cfg-dialog' });
  const el = m.el;
  // Logo: boşken "Upload verifier logo" + Browse; seçilince dosya adı + önizleme + Delete (THETIS)
  const drawLogo = () => {
    $('#cvLogoBox', el).innerHTML = logo
      ? `<span class="cv-logo-name">${esc(logoName)}</span><img class="cv-logo-img" src="${esc(logo)}" alt="Verifier logo"><button type="button" class="btn" id="cvLogoDel">Delete</button>`
      : '<input id="cvLogo" placeholder="Upload verifier logo" readonly><button type="button" class="btn" id="cvBrowse">Browse</button><input type="file" id="cvLogoFile" accept="image/png,image/jpeg,image/gif" hidden>';
    if (logo) { $('#cvLogoDel', el).onclick = () => { logo = null; logoName = ''; drawLogo(); }; return; }
    $('#cvBrowse', el).onclick = () => $('#cvLogoFile', el).click();
    $('#cvLogoFile', el).onchange = e => {
      const f = e.target.files[0]; if (!f) return;
      if (f.size > 280 * 1024) { toast('The logo must be at most 280 KB.'); return; }
      const rd = new FileReader();
      rd.onload = () => { logo = String(rd.result); logoName = f.name; drawLogo(); };
      rd.readAsDataURL(f);
    };
  };
  drawLogo();
  // akreditasyon değiştiyse kapatınca liste + mesaj panosu tazelenir
  let accrChanged = false;
  // kapatınca liste (ortaklık / akreditasyon sayıları) + mesaj panosu tazelenir (THETIS)
  $('#cvClose', el).onclick = () => { m.close(); if (existing || accrChanged) onSaved(); };
  const showTab = async t => {
    el.querySelectorAll('[data-cv-tab]').forEach(b => b.classList.toggle('active', b.dataset.cvTab === t));
    el.querySelectorAll('[data-cv-pane]').forEach(x => { x.hidden = x.dataset.cvPane !== t; });
    $('#cvSave', el).hidden = t !== 'details';
    const pane = $(`[data-cv-pane="${t}"]`, el);
    if (t === 'accr') cfgDrawAccreditations(pane, v, () => { accrChanged = true; });
    if (t === 'docs') cfgDrawVerifierDocs(pane, v);
    if (t === 'partners') renderVerifierPartnerships(pane, v.id);
  };
  el.querySelectorAll('[data-cv-tab]').forEach(b => b.onclick = () => { if (!b.disabled) showTab(b.dataset.cvTab); });
  $('#cvSave', el).onclick = async () => {
    const err = $('#cvErr', el), b = $('#cvSave', el), val = id => $(id, el).value.trim();
    err.hidden = true; b.disabled = true;
    try {
      await api.saveConfigVerifier({ number: val('#cvNumber'), name: val('#cvName'), address: val('#cvAddress'), city: val('#cvCity'),
        country: val('#cvCountry'), principalPlaceOfBusiness: val('#cvPpb'), logo }, existing ? v.id : undefined);
      m.close(); onSaved();
    } catch (e) { err.textContent = (e && e.message) || 'The verifier could not be saved.'; err.hidden = false; b.disabled = false; }
  };
  $('#cvNumber', el).focus();
}
// Config: şirketlerden gelen bekleyen ortaklık istekleri (hesabın tüm doğrulayıcı kurumları)
function verifierPendingBand() {
  const box = document.getElementById('cfgPartnerBand');
  if (box && CURRENT_ME?.workspace === 'Dogrulayici') box.innerHTML = verifierRequestBandHtml();
}
// Doğrulayıcı kurumu penceresi › Companies partnerships: o kurumun ortaklıkları (View / Accept / Reject)
// ---- Accreditations (THETIS): Date ↑ · NAB · Number · Accreditation status · Active; Add accreditation ----
const ACC_STATUS_TIP = 'Accreditation status is set by the System Administrator after consulting the National Accreditation Body. '
  + 'Accredited: companies can select the verifier, MP and ER can be consulted, assessed and verified. '
  + 'Pending: companies can select the verifier and MP and ER can be consulted, but not assessed or verified. '
  + 'Not confirmed, Suspended, Withdrawn: none of these actions are possible.';
const ACC_STATUS_LABEL = { Accredited: 'Accredited', Pending: 'Pending', NotConfirmed: 'Not confirmed', Suspended: 'Suspended', Withdrawn: 'Withdrawn' };
const accDate = d => d ? `${d.slice(8, 10)}-${d.slice(5, 7)}-${d.slice(0, 4)}` : '';
const accStamp = v => { if (!v) return ''; const d = new Date(v); return `${fmtDMY(v)}<br>${d.toTimeString().slice(0, 5)}`; };
async function cfgDrawAccreditations(pane, v, changed) {
  pane.innerHTML = '<p role="status">Loading…</p>';
  let list;
  try { list = (await api.accreditations(v.id)).accreditations || []; }
  catch (e) { pane.innerHTML = `<p role="alert">${esc((e && e.message) || 'The accreditations could not be loaded.')}</p>`; return; }
  const canEdit = CURRENT_ME?.orgRole === 'KurumYoneticisi';
  pane.innerHTML = `<table class="grid cfg-grid acc-grid"><thead><tr><th></th><th>Date ↑</th><th>NAB</th><th>Number</th><th>Accreditation status</th><th>Active</th></tr></thead>
    <tbody>${list.length ? list.map((a, i) => `<tr><td><button type="button" class="btn split" data-acc="${i}">Actions<i></i></button></td>
      <td>${esc(accDate(a.accreditationDate))}</td><td class="cfg-ellipsis" title="${esc(a.nab)}">${esc(a.nab)}</td><td>${esc(a.number)}</td>
      <td>${esc(ACC_STATUS_LABEL[a.status] || '')}</td><td>${a.deactivatedAt ? `<span class="acc-off" title="${esc(`${a.deactivatedBy || ''} ${fmtDMY(a.deactivatedAt)}`.trim())}">Deactivated</span>`
        : a.active ? '<span class="acc-ok" aria-label="Active">✔</span>' : ''}</td></tr>`).join('')
      : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>
    ${canEdit ? '<div class="pagebtns"><button type="button" class="btn" id="accAdd">Add accreditation</button></div>' : ''}`;
  const reload = () => { changed(); cfgDrawAccreditations(pane, v, changed); };
  if ($('#accAdd', pane)) $('#accAdd', pane).onclick = () => openAccreditation(v, null, list.length === 0, reload);
  pane.onclick = e => {
    const b = e.target.closest('[data-acc]'); if (!b) return; e.stopPropagation();
    const a = list[Number(b.dataset.acc)];
    // E2: kayıt silinmez; pasifleştirilir (geçmişte kalır, hiçbir hesaplamada sayılmaz) ve geri alınabilir
    const off = !!a.deactivatedAt;
    popup(b, `<div class="item${canEdit && !off ? '' : ' disabled'}" data-go="edit">Edit</div>
      <div class="item${canEdit ? '' : ' disabled'}" data-go="${off ? 'reactivate' : 'deactivate'}">${off ? 'Reactivate' : 'Deactivate'}</div>`, async go => {
      if (!canEdit) return;
      if (go === 'edit') { if (!off) openAccreditation(v, a, false, reload); return; }
      if (!window.confirm(`${a.number} — ${a.nab}\n\n${off ? 'Reactivate this accreditation record?'
        : 'Deactivate this accreditation record? It will be kept in the history but no longer used. If it is the active record, the most recent other record becomes active.'}`)) return;
      try { await api.setAccreditationActive(v.id, a.id, off); toast(off ? 'Accreditation reactivated' : 'Accreditation deactivated'); reload(); }
      catch (err) { toast((err && err.message) || 'The action could not be completed.'); }
    });
  };
}
function openAccreditation(v, a, first, onSaved) {
  const x = a || { number: '', nab: '', accreditationDate: '', observations: '', status: null, active: true, history: [] };
  const row = (id, label, req, input) => `<div class="cfg-row"><label for="${id}">${label}${req ? ' *' : ''}</label><div>${input}</div></div>`;
  const today = todayISO();
  const m = modal('Accreditation', `<form class="cfg-form acc-form" data-nosubmit autocomplete="off">
      ${row('acNum', 'Accreditation Number', true, `<input id="acNum" maxlength="100" value="${esc(x.number)}">`)}
      ${row('acNab', 'NAB', true, `<input id="acNab" maxlength="200" value="${esc(x.nab)}">`)}
      ${row('acDate', 'Date of Accreditation', true, `<input id="acDate" type="date" max="${today}" value="${esc(x.accreditationDate || '')}">`)}
      ${row('acObs', 'Observations', false, `<textarea id="acObs" rows="3" maxlength="2000">${esc(x.observations || '')}</textarea>`)}
      <div class="cfg-row acc-status"><span class="k">Accreditation status</span><div><button type="button" class="acc-tip" aria-label="About accreditation status" data-tip="${esc(ACC_STATUS_TIP)}">?</button>
        <b>${esc(ACC_STATUS_LABEL[x.status] || '')}</b></div></div>
      <div class="cfg-row"><label for="acActive">Active Accreditation</label><div><input type="checkbox" id="acActive"${x.active || first ? ' checked' : ''}${first ? ' disabled' : ''}></div></div>
      <p class="er-create-error" id="acErr" role="alert" hidden></p>
    </form>
    <h4 class="acc-hist-title">Accreditation Status history</h4>
    <table class="grid cfg-grid acc-hist"><thead><tr><th>Date ↓</th><th>User</th><th>Entity</th><th>Accreditation status</th></tr></thead>
      <tbody>${x.history.length ? x.history.map(h => `<tr><td>${accStamp(h.at)}</td><td>${esc(h.user)}</td><td>${esc(h.entity)}</td><td>${esc(ACC_STATUS_LABEL[h.status] || '')}</td></tr>`).join('')
        : '<tr><td colspan="4"></td></tr>'}</tbody></table>
    <div class="pager">${pagerHtml(x.history.length ? 1 : 0, x.history.length ? 1 : 0, !x.history.length)}<span class="cfg-count">${x.history.length
      ? `Displaying 1 - ${x.history.length} of ${x.history.length}` : 'No data to display'}</span></div>`,
    '<button type="button" class="btn" id="acSave">Save</button><button type="button" class="btn" id="acClose">Close</button>',
    { stacked: true, className: 'cfg-dialog acc-dialog' });
  const el = m.el, err = $('#acErr', el);
  $('.acc-tip', el).onclick = e => { e.preventDefault(); toast(ACC_STATUS_TIP); };
  $('#acClose', el).onclick = m.close;
  const body = notify => ({ number: $('#acNum', el).value.trim(), nab: $('#acNab', el).value.trim(), accreditationDate: $('#acDate', el).value || null,
    observations: $('#acObs', el).value.trim(), active: $('#acActive', el).checked, notify });
  const save = async notify => {
    try { await api.saveAccreditation(v.id, body(notify), a?.id); m.close(); toast(notify ? 'Accreditation saved. The System Administrator has been notified.' : 'Accreditation saved'); onSaved(); }
    catch (e) { err.textContent = (e && e.message) || 'The accreditation could not be saved.'; err.hidden = false; }
  };
  $('#acSave', el).onclick = () => {
    err.hidden = true;
    const b = body(false), miss = [[b.number, 'Accreditation Number'], [b.nab, 'NAB'], [b.accreditationDate, 'Date of Accreditation']].filter(([val]) => !val).map(([, l]) => l);
    if (miss.length) { err.textContent = 'Please fill in the mandatory fields: ' + miss.join(', '); err.hidden = false; return; }
    // THETIS "System Administrator notification": Save and notify · Save without notifying · Cancel
    const w = modal('System Administrator notification', `<p>Accreditation Status needs to be confirmed by System Administrator by consulting the NAB website.</p>
      <p>Verifier will only be able to submit information under this Accreditation record if Accreditation Status is set to Pending or Accredited.</p>
      <p>Please indicate if you wish to save the Accreditation details and notify the System Administrator to proceed with the confirmation.</p>`,
      '<span class="acc-notify-btns"><button type="button" class="btn" id="anYes">Save and notify</button><button type="button" class="btn" id="anNo">Save without notifying</button><button type="button" class="btn" id="anCancel">Cancel</button></span>',
      { stacked: true, className: 'acc-notify-dialog' });
    $('#anCancel', w.el).onclick = w.close;
    $('#anYes', w.el).onclick = () => { w.close(); save(true); };
    $('#anNo', w.el).onclick = () => { w.close(); save(false); };
  };
  $('#acNum', el).focus();
}
// Documents (THETIS): akreditasyonu destekleyen belgeler — Upload document / Delete (tarayıcıda saklanır)
function cfgDrawVerifierDocs(pane, v) {
  return drawServerDocs(pane, 'verifier', v.id, CURRENT_ME?.orgRole !== 'SaltOkuyucu');
}

// ---- Sistem yöneticisi: Flag State hesapları — yetkili makamlara danışarak yasal yetkiyi onaylar ----
// H50: sistem yöneticisinin hesap yönetimi — bütün kullanıcılar; askıya al / yeniden etkinleştir / kilidi aç /
// parola sıfırlama e-postası / işlem geçmişi. İş verisine (rapor, plan) erişim yok.
const ADM_USER_STATUS_CLASS = { Active: 'adm-ok', Suspended: 'adm-bad', Locked: 'adm-bad', Expired: 'adm-warn', 'Flag State not confirmed': 'adm-warn' };
const ADM_ACTION_TEXT = { Suspended: 'Suspended', Reactivated: 'Reactivated', Unlocked: 'Unlocked', PasswordResetSent: 'Password reset email sent' };
async function renderAdminUsers() {
  $('#view').innerHTML = messageBoardHtml('users') + '<section class="detail cfg"><h2 class="pub-title">Users</h2><div id="admUsers"><p role="status">Loading…</p></div></section>';
  bindMessageBoard('users');
  let users;
  try { users = (await api.adminUsers()).users || []; }
  catch (e) { $('#admUsers').innerHTML = `<p role="alert">${esc((e && e.message) || 'The users could not be loaded.')}</p>`; return; }
  const box = $('#admUsers'); if (!box) return;
  const f = state.admUsers ||= { q: '', type: '', status: '' };
  const types = uniq(users.map(u => u.organizationType).filter(Boolean)).sort();
  const statuses = uniq(users.map(u => u.status)).sort();
  const opt = (list, cur, all) => `<option value="">${all}</option>${list.map(v => `<option${v === cur ? ' selected' : ''}>${esc(v)}</option>`).join('')}`;
  const COLS = [{ key: 'userName', label: 'Username' }, { key: 'name', label: 'Name' }, { key: 'email', label: 'Email' }, { key: 'organization', label: 'Organization' },
    { key: 'organizationType', label: 'Type' }, { key: 'status', label: 'Status' }, { key: 'lastLogin', label: 'Last login', value: u => u.lastLogin ? fmtDMY(u.lastLogin) : '' }];
  let shown = [];
  const draw = () => {
    const q = f.q.trim().toLowerCase();
    shown = users.filter(u => (!q || [u.userName, u.name, u.email, u.organization].some(v => (v || '').toLowerCase().includes(q)))
      && (!f.type || u.organizationType === f.type) && (!f.status || u.status === f.status));
    $('#admUserRows', box).innerHTML = shown.length ? shown.map((u, i) => `<tr><td><button type="button" class="btn split" data-adm-user="${i}">Actions<i></i></button></td>
        <td>${esc(u.userName)}${u.isMe ? ' <span class="adm-me">(you)</span>' : ''}</td><td>${esc(u.name || '')}</td><td class="cfg-ellipsis" title="${esc(u.email || '')}">${esc(u.email || '')}</td>
        <td class="cfg-ellipsis" title="${esc(u.organization || '')}">${esc(u.organization || '')}</td><td>${esc(u.organizationType)}</td>
        <td><span class="${ADM_USER_STATUS_CLASS[u.status] || ''}">${esc(u.status)}</span></td><td>${u.lastLogin ? `${fmtDMY(u.lastLogin)} ${new Date(u.lastLogin).toTimeString().slice(0, 5)}` : ''}</td></tr>`).join('')
      : '<tr><td colspan="8">No records found!</td></tr>';
    $('#admUserCount', box).textContent = shown.length ? `Displaying 1 - ${shown.length} of ${shown.length}` : 'No data to display';
  };
  box.innerHTML = `<form class="cfg-filter" id="admUserFilter">
      <label>Search<input name="q" value="${esc(f.q)}" placeholder="Username, name, email or organization"></label>
      <label>Type<select name="type">${opt(types, f.type, 'All')}</select></label>
      <label>Status<select name="status">${opt(statuses, f.status, 'All')}</select></label>
      <div class="cfg-filter-btns"><button class="btn" type="submit">Search</button><button class="btn" type="button" id="admUserReset">Reset</button></div></form>
    <table class="grid cfg-grid"><thead><tr><th></th><th>Username</th><th>Name</th><th>Email</th><th>Organization</th><th>Type</th><th>Status</th><th>Last login</th></tr></thead>
      <tbody id="admUserRows"></tbody></table>
    <div class="pager">${pagerHtml(1, 1)}<a class="exp" data-adm-exp="pdf">PDF</a><a class="exp" data-adm-exp="xls">XLS</a><a class="exp" data-adm-exp="csv">CSV</a><span class="cfg-count" id="admUserCount"></span></div>`;
  draw();
  $('#admUserFilter', box).onsubmit = e => { e.preventDefault(); Object.assign(f, Object.fromEntries(new FormData(e.target))); draw(); };
  $('#admUserReset', box).onclick = () => { Object.assign(f, { q: '', type: '', status: '' }); renderAdminUsers(); };
  box.querySelectorAll('[data-adm-exp]').forEach(a => a.onclick = () => {
    const t = a.dataset.admExp;
    if (t === 'pdf') exportPdf(COLS, shown, 'users.pdf', 'Users');
    else if (t === 'xls') exportXls(COLS, shown, 'users.xls'); else exportCsv(COLS, shown, 'users.csv');
  });
  const act = async (u, action, reason) => {
    try {
      const r = await api.adminUserAction(u.id, action, reason);
      toast(r.message || `${u.userName}: ${r.status || 'done'}`);
      renderAdminUsers();
      return true;
    } catch (e) { return (e && e.message) || 'The action could not be completed.'; }
  };
  // gerekçeli onay penceresi (askıya almada gerekçe zorunlu)
  const confirmBox = (u, title, text, action, reasonRequired) => {
    const w = modal(title, `<div class="er-confirm"><p>${text}</p>
        <label class="l" for="admReason"><b>Reason${reasonRequired ? ' *' : ''}</b></label>
        <textarea id="admReason" rows="4" maxlength="1000" style="width:100%;box-sizing:border-box"></textarea>
        <p class="er-create-error" id="admErr" role="alert" hidden></p></div>`,
      '<button type="button" class="btn dark" id="admOk">Confirm</button><button type="button" class="btn" id="admCancel">Cancel</button>');
    $('#admCancel', w.el).onclick = w.close;
    $('#admReason', w.el).focus();
    $('#admOk', w.el).onclick = async () => {
      const reason = $('#admReason', w.el).value.trim(), err = $('#admErr', w.el);
      if (reasonRequired && !reason) { err.textContent = 'Please enter the reason.'; err.hidden = false; return; }
      $('#admOk', w.el).disabled = true;
      const r = await act(u, action, reason);
      if (r === true) w.close(); else { err.textContent = r; err.hidden = false; $('#admOk', w.el).disabled = false; }
    };
  };
  $('#admUserRows', box).onclick = e => {
    const b = e.target.closest('[data-adm-user]'); if (!b) return; e.stopPropagation();
    const u = shown[Number(b.dataset.admUser)];
    const item = (go, label, on) => `<div class="item${on ? '' : ' disabled'}"${on ? '' : ' aria-disabled="true"'} data-go="${go}">${label}</div>`;
    const flag = u.managedInFlagStates;
    popup(b, item('suspend', 'Suspend account', u.status !== 'Suspended' && !u.isMe && !flag)
      + item('reactivate', 'Reactivate account', u.status === 'Suspended' && !flag)
      + item('unlock', 'Unlock account', u.status === 'Locked')
      + item('reset', 'Send password reset email', Boolean(u.email) && !flag)
      + item('history', 'History', true), async go => {
      if (go === 'suspend') confirmBox(u, 'Suspend account', `The account <b>${esc(u.userName)}</b> (${esc(u.organization || '')}) will be suspended. The user will be logged out and will not be able to log in until the account is reactivated. The user is informed by email.`, 'suspend', true);
      else if (go === 'reactivate') confirmBox(u, 'Reactivate account', `The account <b>${esc(u.userName)}</b> will be reactivated and the user will be able to log in again.`, 'reactivate', false);
      else if (go === 'unlock') { const r = await act(u, 'unlock'); if (r !== true) toast(r); }
      else if (go === 'reset') {
        if (!window.confirm(`Send a password reset email to ${u.email}?`)) return;
        const r = await act(u, 'send-password-reset'); if (r !== true) toast(r);
      } else if (go === 'history') {
        let ev = [];
        try { ev = (await api.adminUserHistory(u.id)).events || []; } catch (err) { toast((err && err.message) || 'The history could not be loaded.'); return; }
        const w = modal(`Account history — ${u.userName}`, `<table class="grid cfg-grid"><thead><tr><th>Date</th><th>Action</th><th>By</th><th>Reason</th></tr></thead>
          <tbody>${ev.length ? ev.map(x => `<tr><td>${accStamp(x.at)}</td><td>${esc(ADM_ACTION_TEXT[x.action] || x.action)}</td><td>${esc(x.byUserName)}</td><td>${esc(x.reason || '')}</td></tr>`).join('')
            : '<tr><td colspan="4">No records found!</td></tr>'}</tbody></table>`, '<button type="button" class="btn" id="admHClose">Close</button>', { className: 'cfg-dialog' });
        $('#admHClose', w.el).onclick = w.close;
      }
    });
  };
}

// H19: sistem yöneticisi duyurusu (ör. planlı bakım) — hedef kitlenin mesaj panosuna düşer
const AUDIENCE_TEXT = { All: 'All users', Sirket: 'Companies', Dogrulayici: 'Verifiers', YetkiliIdare: 'Administering Authority and Flag States' };
async function renderAdminAnnouncements() {
  $('#view').innerHTML = messageBoardHtml('announcements') + `<section class="detail cfg"><h2 class="pub-title">Announcements</h2>
    <form class="adm-ann" id="annForm">
      <div class="cfg-row"><label for="annText">Message *</label><div><textarea id="annText" rows="4" maxlength="2000" style="width:100%;box-sizing:border-box"
        placeholder="e.g. The system will be unavailable on Sunday from 02:00 to 04:00 for planned maintenance."></textarea></div></div>
      <div class="cfg-row"><label for="annLevel">Type *</label><div><select id="annLevel"><option>Info</option><option>Warning</option><option>Error</option></select></div></div>
      <div class="cfg-row"><label for="annAud">Send to *</label><div><select id="annAud">${Object.entries(AUDIENCE_TEXT).map(([k, v]) => `<option value="${k}">${esc(v)}</option>`).join('')}</select></div></div>
      <p class="er-create-error" id="annErr" role="alert" hidden></p>
      <div class="formbtns"><button type="submit" class="btn dark" id="annSend">Publish</button></div></form>
    <h3 class="wsec-title">Published announcements</h3><div id="annList"><p role="status">Loading…</p></div></section>`;
  bindMessageBoard('announcements');
  $('#annForm').onsubmit = async e => {
    e.preventDefault();
    const text = $('#annText').value.trim(), err = $('#annErr');
    err.hidden = true;
    if (!text) { err.textContent = 'Please enter the message.'; err.hidden = false; return; }
    if (!window.confirm(`Publish this announcement to: ${AUDIENCE_TEXT[$('#annAud').value]}?`)) return;
    $('#annSend').disabled = true;
    try {
      const r = await api.announce({ text, level: $('#annLevel').value, audience: $('#annAud').value });
      toast(`Announcement published to ${r.recipients} user(s).`); renderAdminAnnouncements();
    } catch (ex) { err.textContent = (ex && ex.message) || 'The announcement could not be published.'; err.hidden = false; $('#annSend').disabled = false; }
  };
  let list = [];
  try { list = (await api.announcements()).announcements || []; } catch (e) { /* liste boş */ }
  const box = $('#annList'); if (!box) return;
  box.innerHTML = `<table class="grid cfg-grid"><thead><tr><th>Date</th><th>Type</th><th>Sent to</th><th>Recipients</th><th>By</th><th>Message</th></tr></thead>
    <tbody>${list.length ? list.map(a => `<tr><td>${accStamp(a.createdAt)}</td><td>${esc(a.level)}</td><td>${esc(AUDIENCE_TEXT[a.audience] || a.audience)}</td>
      <td>${a.recipients}</td><td>${esc(a.byUserName)}</td><td>${esc(a.text)}</td></tr>`).join('') : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>`;
}

async function renderAdminFlagStates() {
  // H47: yöneticinin bildirimleri (ör. onay bekleyen Bayrak Devleti başvurusu) bu ekranda da görünür
  $('#view').innerHTML = messageBoardHtml('flagstates') + '<section class="detail cfg"><h2 class="pub-title">Flag State accounts</h2><div id="admFs"><p role="status">Loading…</p></div></section>';
  bindMessageBoard('flagstates');
  let list;
  try { list = (await api.adminFlagStates()).flagStates || []; }
  catch (e) { $('#admFs').innerHTML = `<p role="alert">${esc((e && e.message) || 'The flag state accounts could not be loaded.')}</p>`; return; }
  const box = $('#admFs'); if (!box) return;
  box.innerHTML = `<table class="grid cfg-grid adm-fs"><thead><tr><th>Flag State</th><th>Name</th><th>Username</th><th>Email</th><th>Telephone</th><th>City</th><th>Activated on</th><th>Status</th><th></th></tr></thead>
    <tbody>${list.length ? list.map((f, i) => `<tr><td>${esc(f.country || '')}</td><td>${esc(f.user || f.name)}</td><td>${esc(f.userName || '')}</td>
      <td>${esc(f.email || '')}</td><td>${esc(f.telephone || '')}</td><td>${esc(f.city || '')}</td><td>${accStamp(f.activatedAt)}</td>
      <td>${{ Confirmed: 'Confirmed', Suspended: 'Suspended' }[f.status] || 'Pending confirmation'}</td>
      <td>${f.status === 'Confirmed' ? `<button type="button" class="btn" data-fs-act="suspend" data-i="${i}">Suspend</button>`
        : f.status === 'Suspended' ? `<button type="button" class="btn" data-fs-act="reactivate" data-i="${i}">Reactivate</button>`
        : `<button type="button" class="btn" data-fs="${i}">Confirm mandate</button> <button type="button" class="btn" data-fs-act="reject" data-i="${i}">Reject</button>`}</td></tr>`).join('')
      : '<tr><td colspan="9">No records found!</td></tr>'}</tbody></table>`;
  box.querySelectorAll('[data-fs]').forEach(b => b.onclick = async () => {
    const f = list[Number(b.dataset.fs)];
    // H46: yasal yetki onayı da onay penceresiyle (geri alınamaz; kullanıcıya e-posta gider)
    if (!window.confirm(`${f.country || ''} — ${f.user || f.name}

Confirm the legal mandate of this Flag State account? The user will be able to log in and see the ships flying this flag.`)) return;
    try { await api.confirmFlagState(f.id); toast(`${f.user || f.name}: legal mandate confirmed. The user has been informed by email.`); renderAdminFlagStates(); }
    catch (e) { toast((e && e.message) || 'The account could not be confirmed.'); }
  });
  // H46: başvuruyu reddet · onaylı hesabı askıya al · askıdakini yeniden etkinleştir (onaylı)
  const FS_ACT = {
    reject: ['Reject this Flag State application? The account will be removed and the user informed by email.', 'application rejected'],
    suspend: ['Suspend this Flag State account? The user will no longer be able to log in or see any data.', 'account suspended'],
    reactivate: ['Reactivate this Flag State account? The user will be able to log in again.', 'account reactivated'],
  };
  box.querySelectorAll('[data-fs-act]').forEach(b => b.onclick = async () => {
    const f = list[Number(b.dataset.i)], act = b.dataset.fsAct;
    if (!window.confirm(`${f.country || ''} — ${f.user || f.name}

${FS_ACT[act][0]}`)) return;
    try { await api.flagStateAction(f.id, act); toast(`${f.user || f.name}: ${FS_ACT[act][1]}. The user has been informed by email.`); renderAdminFlagStates(); }
    catch (e) { toast((e && e.message) || 'The action could not be completed.'); }
  });
}

// ---- Sistem yöneticisi: akreditasyon onayı (NAB'a danışarak durum belirler) ----
/* ---- Kural profilleri (sistem yönetimi): hesap değerlerinin sürümleri, iki kişili onay (rapor Ek A.5) ---- */
const RP_STATE = { Draft: 'Draft', PendingApproval: 'Pending approval', Rejected: 'Rejected', Scheduled: 'Approved (not yet in force)', InForce: 'In force', Superseded: 'Superseded' };
const RP_REGIME = { Mrv: 'MRV', Ets: 'ETS', Dcs: 'DCS' };
const rpDate = d => d ? fmtDMY(String(d).slice(0, 10)) : '—';
// karşılaştırmadaki parametre adı okunur biçimde ("coverage.non-EU→EU" → "Coverage rate: non-EU→EU")
function rpParamLabel(key) {
  const [group, ...rest] = key.split('.'), name = rest.join('.');
  if (group === 'gwp') return `GWP ${name === 'CH4' ? 'CH₄' : 'N₂O'}`;
  if (group === 'fuels') { const [fuel, part] = [rest[0], rest[1]]; return part === 'label' ? `Fuel name: ${fuel}` : `Emission factor: ${fuel} ${part.replace('2', '₂').replace('4', '₄')}`; }
  if (group === 'coverage') return `Coverage rate: ${name}`;
  if (group === 'methaneSlip') return `Methane slip: ${name}`;
  if (group === 'phaseIn') return `ETS phase-in rate ${name}`;
  return { nonCo2FromYear: 'CH₄ and N₂O included in ETS from', iceFactor: 'Ice class factor', validFrom: 'Valid from' }[key] || key;
}
async function renderRuleProfiles() {
  $('#view').innerHTML = `<section class="detail cfg rp-page"><h2 class="pub-title">Rule profiles</h2>
    <p class="rp-lead">The emission factors, coverage rates, ETS phase-in rates and GWP values used in the calculations. A new version is prepared from
      the version in force, approved by a second system administrator and applies from its valid-from date; past calculations do not change.</p>
    <div class="rp-new"><label for="rpRegime">Regime</label><select id="rpRegime"><option value="Mrv">MRV</option><option value="Ets">ETS</option><option value="Dcs">DCS</option></select>
      <button type="button" class="btn" id="rpCreate">New draft</button></div>
    <div id="rpList"><p role="status">Loading…</p></div></section>`;
  $('#rpCreate').onclick = async () => {
    try { const d = await api.createRegimeProfile($('#rpRegime').value); location.hash = `#private/ruleprofiles/${d.profile.id}`; }
    catch (e) { toast(e?.message || 'The draft could not be created.'); }
  };
  let list;
  try { list = (await api.regimeProfiles()).profiles; }
  catch (e) { $('#rpList').innerHTML = `<p role="alert">${esc(e?.message || 'The rule profiles could not be loaded.')}</p>`; return; }
  const box = $('#rpList'); if (!box) return;
  box.innerHTML = `<table class="grid cfg-grid rp-grid"><thead><tr><th>Regime</th><th>Version</th><th>Rule version</th><th>Status</th><th>Valid from</th>
      <th>Prepared by</th><th>Approved by</th><th></th></tr></thead>
    <tbody>${list.length ? list.map(p => `<tr class="rp-${p.state.toLowerCase()}"><td>${esc(RP_REGIME[p.regime] || p.regime)}</td><td>${p.version}</td><td>${esc(p.ruleVersion)}</td>
      <td><span class="rp-state">${esc(RP_STATE[p.state] || p.state)}</span></td><td>${rpDate(p.validFrom)}</td><td>${esc(p.preparedBy || '—')}</td><td>${esc(p.approvedBy || '—')}</td>
      <td><a class="btn" href="#private/ruleprofiles/${esc(p.id)}">View</a></td></tr>`).join('') : '<tr><td colspan="8">No records found!</td></tr>'}</tbody></table>`;
}
async function renderRuleProfile(id) {
  $('#view').innerHTML = '<section class="detail cfg rp-page"><p role="status">Loading…</p></section>';
  let d;
  try { d = await api.regimeProfile(id); }
  catch (e) { $('#view').innerHTML = `<section class="detail cfg rp-page"><p role="alert">${esc(e?.message || 'The rule version was not found.')}</p><a class="btn" href="#private/ruleprofiles">Back</a></section>`; return; }
  const p = d.profile, v = d.parameters, edit = d.canEdit;
  const num = (name, value, step = 'any') => edit ? `<input type="number" step="${step}" min="0" data-rp="${esc(name)}" value="${esc(String(value))}" aria-label="${esc(name)}">` : esc(String(value));
  const fuels = Object.entries(v.fuels).map(([k, f]) => `<tr><th scope="row">${esc(f.label)} <small>(${esc(k)})</small></th>
    <td>${num(`fuels.${k}.co2`, f.co2)}</td><td>${num(`fuels.${k}.ch4`, f.ch4)}</td><td>${num(`fuels.${k}.n2o`, f.n2o)}</td></tr>`).join('');
  const kv = (group, obj) => Object.entries(obj).map(([k, x]) => `<tr><th scope="row">${esc(k)}</th><td>${num(`${group}.${k}`, x)}</td></tr>`).join('');
  const phase = Object.entries(v.phaseIn).map(([y, x]) => `<tr><th scope="row">${esc(y)}</th><td>${num(`phaseIn.${y}`, x)}</td></tr>`).join('');
  $('#view').innerHTML = `<section class="detail cfg rp-page">
    <p><a href="#private/ruleprofiles">‹ Rule profiles</a></p>
    <h2 class="pub-title">${esc(RP_REGIME[p.regime] || p.regime)} · ${esc(p.ruleVersion)}</h2>
    <dl class="rp-meta"><div><dt>Status</dt><dd>${esc(RP_STATE[p.state] || p.state)}</dd></div>
      <div><dt>Prepared by</dt><dd>${esc(p.preparedBy || '—')}</dd></div><div><dt>Approved by</dt><dd>${esc(p.approvedBy || '—')}</dd></div>
      ${p.rejectReason ? `<div><dt>Reason for rejection</dt><dd>${esc(p.rejectReason)}</dd></div>` : ''}</dl>
    <div class="rp-form">
      <label for="rpName">Rule version</label>${edit ? `<input id="rpName" maxlength="40" value="${esc(p.ruleVersion)}">` : `<span>${esc(p.ruleVersion)}</span>`}
      <label for="rpFrom">Valid from</label>${edit ? `<input id="rpFrom" type="date" min="2018-01-01" value="${esc(p.validFrom)}">` : `<span>${rpDate(p.validFrom)}</span>`}
      <label for="rpBasis">Legal basis</label>${edit ? `<input id="rpBasis" maxlength="500" value="${esc(p.legalBasis || '')}">` : `<span>${esc(p.legalBasis || '—')}</span>`}
      <label for="rpSource">Factor source</label>${edit ? `<input id="rpSource" maxlength="120" value="${esc(p.factorSource || '')}">` : `<span>${esc(p.factorSource || '—')}</span>`}
    </div>
    <div class="rp-tables">
      <table class="grid cfg-grid"><caption>GWP (100 years)</caption><tbody><tr><th scope="row">CH₄</th><td>${num('gwp.ch4', d.gwpCh4)}</td></tr><tr><th scope="row">N₂O</th><td>${num('gwp.n2o', d.gwpN2o)}</td></tr></tbody></table>
      <table class="grid cfg-grid"><caption>Coverage rate by scope category</caption><tbody>${kv('coverage', v.coverage)}</tbody></table>
      <table class="grid cfg-grid"><caption>ETS phase-in rate by year</caption><tbody>${phase}</tbody></table>
      <table class="grid cfg-grid"><caption>Other</caption><tbody><tr><th scope="row">CH₄ and N₂O included in ETS from</th><td>${num('nonCo2FromYear', v.nonCo2FromYear, '1')}</td></tr>
        <tr><th scope="row">Ice class factor</th><td>${num('iceFactor', v.iceFactor)}</td></tr></tbody></table>
      <table class="grid cfg-grid"><caption>Methane slip [% of fuel]</caption><tbody>${kv('methaneSlip', v.methaneSlip)}</tbody></table>
    </div>
    <table class="grid cfg-grid rp-fuels"><caption>Emission factors [t per t of fuel]</caption><thead><tr><th>Fuel</th><th>CO₂</th><th>CH₄</th><th>N₂O</th></tr></thead><tbody>${fuels}</tbody></table>
    <p class="rp-note">The fuel, machine and scope lists are defined by the software; a new fuel or method needs a software change.</p>
    <div id="rpReview"></div>
    <p class="er-create-error" id="rpErr" role="alert" hidden></p>
    <div class="rp-actions">${edit ? '<button type="button" class="btn" id="rpSave">Save</button><button type="button" class="btn dark" id="rpSubmit">Submit for approval</button>' : ''}
      ${d.canApprove ? '<button type="button" class="btn dark" id="rpApprove">Approve</button><button type="button" class="btn" id="rpReject">Reject</button>' : ''}</div>
  </section>`;
  const err = $('#rpErr');
  const fail = e => { err.textContent = e?.message || 'The action could not be completed.'; err.hidden = false; };
  const read = () => {
    const parameters = JSON.parse(JSON.stringify(v));
    let gwpCh4 = d.gwpCh4, gwpN2o = d.gwpN2o;
    document.querySelectorAll('[data-rp]').forEach(input => {
      const value = Number(input.value), path = input.dataset.rp.split('.');
      if (path[0] === 'gwp') { if (path[1] === 'ch4') gwpCh4 = value; else gwpN2o = value; return; }
      if (path[0] === 'fuels') parameters.fuels[path[1]][path[2]] = value;
      else if (path.length === 1) parameters[path[0]] = value;
      else parameters[path[0]][path.slice(1).join('.')] = value;
    });
    return { ruleVersion: $('#rpName').value, validFrom: $('#rpFrom').value, legalBasis: $('#rpBasis').value, factorSource: $('#rpSource').value, gwpCh4, gwpN2o, parameters };
  };
  if (edit) {
    $('#rpSave').onclick = async () => { err.hidden = true; try { await api.updateRegimeProfile(id, read()); toast('Saved'); renderRuleProfile(id); } catch (e) { fail(e); } };
    $('#rpSubmit').onclick = async () => {
      err.hidden = true;
      try { await api.updateRegimeProfile(id, read()); await api.regimeProfileAction(id, 'submit'); toast('Submitted for approval'); renderRuleProfile(id); } catch (e) { fail(e); }
    };
  }
  if (d.canApprove) {
    // onaylayan yalnız değişen değerleri ve etkilenecek kayıtları görür
    try {
      const [diff, impact] = await Promise.all([api.regimeProfileDiff(id), api.regimeProfileImpact(id)]);
      $('#rpReview').innerHTML = `<h3>Changes compared with ${esc(diff.baseRuleVersion || 'the previous version')}</h3>
        <table class="grid cfg-grid rp-diff"><thead><tr><th>Parameter</th><th>Previous</th><th>New</th></tr></thead><tbody>${diff.changes.length
          ? diff.changes.map(c => `<tr><td>${esc(rpParamLabel(c.parameter))}</td><td>${esc(c.old ?? '—')}</td><td><b>${esc(c.new ?? '—')}</b></td></tr>`).join('')
          : '<tr><td colspan="3">No changes</td></tr>'}</tbody></table>
        <h3>Impact</h3><p>If approved, ${impact.voyages} recorded voyage(s) dated from ${rpDate(p.validFrom)} were calculated with another version; ${impact.draftReports} draft report(s)
          would be recalculated by the company and ${impact.lockedReports} submitted report(s) would go through the revision route. No calculation changes by itself.</p>`;
    } catch (e) { fail(e); }
    $('#rpApprove').onclick = async () => { err.hidden = true; try { await api.regimeProfileAction(id, 'approve'); toast('Approved'); renderRuleProfile(id); } catch (e) { fail(e); } };
    $('#rpReject').onclick = async () => {
      const reason = window.prompt(i18n('Reason for rejection'));
      if (reason === null) return;
      err.hidden = true; try { await api.regimeProfileAction(id, 'reject', reason); toast('Rejected'); renderRuleProfile(id); } catch (e) { fail(e); }
    };
  }
}

async function renderAdminAccreditations() {
  // H47: yöneticinin bildirimleri (ör. onay bekleyen Bayrak Devleti başvurusu) bu ekranda da görünür
  $('#view').innerHTML = messageBoardHtml('accreditations') + '<section class="detail cfg"><h2 class="pub-title">Verifier accreditations</h2><div id="admAcc"><p role="status">Loading…</p></div></section>';
  bindMessageBoard('accreditations');
  let list;
  try { list = (await api.adminAccreditations()).accreditations || []; }
  catch (e) { $('#admAcc').innerHTML = `<p role="alert">${esc((e && e.message) || 'The accreditations could not be loaded.')}</p>`; return; }
  const box = $('#admAcc'); if (!box) return;
  const opts = cur => ['', ...Object.keys(ACC_STATUS_LABEL)].map(k => `<option value="${k}"${k === (cur || '') ? ' selected' : ''}>${k ? ACC_STATUS_LABEL[k] : ''}</option>`).join('');
  box.innerHTML = `<table class="grid cfg-grid adm-acc"><thead><tr><th>Verifier</th><th>Number</th><th>NAB</th><th>Date</th><th>Observations</th><th>Notified</th><th>Active</th><th>Accreditation status</th><th></th></tr></thead>
    <tbody>${list.length ? list.map((a, i) => `<tr><td>${esc(a.verifier)}</td><td>${esc(a.number)}</td><td>${esc(a.nab)}</td><td>${esc(accDate(a.accreditationDate))}</td>
      <td class="adm-obs">${esc(a.observations || '')}</td><td>${accStamp(a.notifiedAt)}</td><td>${a.deactivatedAt ? '<span class="acc-off">Deactivated</span>' : a.active ? '<span class="acc-ok">✔</span>' : ''}</td>
      <td><select data-adm-acc="${i}" aria-label="Accreditation status of ${esc(a.verifier)}"${a.deactivatedAt ? ' disabled title="Deactivated by the verifier"' : ''}>${opts(a.status)}</select></td>
      <td><button type="button" class="btn" data-adm-hist="${i}">History</button></td></tr>`).join('')
      : '<tr><td colspan="9">No records found!</td></tr>'}</tbody></table>`;
  // H49: akreditasyon durum geçmişi sistem yöneticisine de gösterilir
  box.querySelectorAll('[data-adm-hist]').forEach(b => b.onclick = () => {
    const a = list[Number(b.dataset.admHist)], h = a.history || [];
    const w = modal(`Accreditation status history — ${a.verifier}`, `<table class="grid cfg-grid"><thead><tr><th>Date</th><th>User</th><th>Entity</th><th>Accreditation status</th></tr></thead>
      <tbody>${h.length ? h.map(e => `<tr><td>${accStamp(e.at)}</td><td>${esc(e.user || '')}</td><td>${esc(e.entity || '')}</td><td>${esc(ACC_STATUS_LABEL[e.status] || e.status || '')}</td></tr>`).join('')
        : '<tr><td colspan="4">No records found!</td></tr>'}</tbody></table>`, '<button type="button" class="btn" id="admHistClose">Close</button>', { className: 'cfg-dialog' });
    $('#admHistClose', w.el).onclick = w.close;
  });
  box.querySelectorAll('[data-adm-acc]').forEach(s => s.onchange = async () => {
    const a = list[Number(s.dataset.admAcc)];
    if (!s.value) { s.value = a.status || ''; return; }
    // H48: durum seçilince hemen kaydedilmez; onay istenir, doğrulayıcıya e-postayla bildirilir
    if (!window.confirm(`${a.verifier} (${a.number})\nChange the accreditation status from "${ACC_STATUS_LABEL[a.status] || 'not set'}" to "${ACC_STATUS_LABEL[s.value]}"?\nThe verifier will be informed by email.`)) { s.value = a.status || ''; return; }
    try { await api.setAccreditationStatus(a.id, s.value); toast(`${a.verifier}: ${ACC_STATUS_LABEL[s.value]}`); renderAdminAccreditations(); }
    catch (e) { toast((e && e.message) || 'The status could not be changed.'); s.value = a.status || ''; }
  });
}

const CFG_NATURES_ALL = () => CFG_NATURES;
function renderVerifierPartnerships(body, verifierId) {
  const f = { q: '', nature: '', status: '' };
  const draw = async () => {
    const all = await loadPartnerships();
    verifierPendingBand();
    if (!body.isConnected) return;
    const mine = all.filter(r => !verifierId || r.verifierId === verifierId);
    const rows = mine.filter(r => (!f.q || (r.companyName || '').toLowerCase().includes(f.q.toLowerCase()))
      && (!f.nature || r.companyNature === f.nature) && (!f.status || r.status === f.status));
    const natures = [...new Set([...CFG_NATURES_ALL(), ...mine.map(r => r.companyNature).filter(Boolean)])];
    body.innerHTML = `<form class="cfg-psearch" data-nosubmit>
        <label for="vpQ">Company</label><input id="vpQ" value="${esc(f.q)}">
        <label for="vpNature">Nature</label><select id="vpNature"><option value=""></option>${natures.map(n => `<option${n === f.nature ? ' selected' : ''}>${esc(n)}</option>`).join('')}</select>
        <label for="vpStatus">Partnership</label><select id="vpStatus"><option value=""></option>${Object.keys(PARTNER_STATUS).map(k => `<option value="${k}"${k === f.status ? ' selected' : ''}>${PARTNER_STATUS[k]}</option>`).join('')}</select>
        <div class="cfg-psearch-btns"><button type="submit" class="btn" id="vpSearch">Search</button><button type="button" class="btn" id="vpReset">Reset</button></div>
      </form>
      <table class="grid cfg-grid cfg-ptable"><thead><tr><th></th><th>Nature</th><th>Number</th><th>Name</th><th>Country</th><th>Partnership</th></tr></thead>
      <tbody>${rows.length ? rows.map((r, i) => `<tr><td><button type="button" class="btn split" data-vc="${i}">Actions<i></i></button></td>
        <td>${esc(r.companyNature || '')}</td><td>${esc(r.companyNumber || '')}</td><td>${esc(r.companyName)}</td><td>${esc(r.companyCountry || '')}</td>
        <td>${esc(PARTNER_STATUS[r.status] || r.status)}</td></tr>`).join('') : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(rows.length ? 1 : 0, rows.length ? 1 : 0, !rows.length)}<span class="cfg-count">${rows.length
        ? `Displaying 1 - ${rows.length} of ${rows.length}` : 'No data to display'}</span></div>`;
    $('#vpSearch', body).onclick = () => { f.q = $('#vpQ', body).value.trim(); f.nature = $('#vpNature', body).value; f.status = $('#vpStatus', body).value; draw(); };
    $('#vpReset', body).onclick = () => { f.q = ''; f.nature = ''; f.status = ''; draw(); };
    body.onclick = e => {
      const b = e.target.closest('[data-vc]'); if (!b) return; e.stopPropagation();
      const r = rows[Number(b.dataset.vc)];
      popup(b, '<div class="item" data-go="view">View</div>', () => cfgCompanyPartnershipDetails(r.id, draw));
    };
  };
  draw();
}
// THETIS "Company partnership details" (doğrulayıcı): şirket künyesi + Observation/Edit + Partnership history;
// Partnership ▾ Accept · Reject · Request · Revoke · Re-establish
async function cfgCompanyPartnershipDetails(id, onChange) {
  let p;
  try { p = await api.partnership(id); } catch (err) { toast(err.message || 'Could not load the partnership.'); return; }
  const canAct = CURRENT_ME?.orgRole !== 'SaltOkuyucu' && !CURRENT_ME?.createdUser;
  const fmtAt = v => v ? `${fmtDMY(v)}<br>${new Date(v).toTimeString().slice(0, 5)}` : '';
  const hist = p.history || [];
  const w = modal('Company partnership details', `<div class="cfg-pd">
      <div class="cfg-pd-grid">
        ${field('Nature', p.companyNature)}${field('Address', p.companyAddress)}
        ${field('Number', p.companyNumber)}${field('Country', p.companyCountry)}
        ${field('Name', p.companyName)}${field('Principal place of business', p.companyPpb)}
        ${field('Registered by', p.registeredBy || p.companyOrg || '')}${field('Partnership', PARTNER_STATUS[p.status] || p.status)}
      </div>
      <div class="cfg-pd-obs"><span>Observation</span><div id="pdObs">${esc(p.observation || '')}</div></div>
      <button type="button" class="btn" id="pdEdit"${CURRENT_ME?.orgRole !== 'SaltOkuyucu' ? '' : ' disabled'}>Edit</button>
      <div class="section-title">Partnership history</div>
      <table class="grid cfg-grid cfg-hgrid"><thead><tr><th>Date</th><th>User</th><th>Entity</th><th>Action</th><th>Partnership</th><th>Observation</th></tr></thead>
        <tbody>${hist.length ? hist.map(h => `<tr><td>${fmtAt(h.at)}</td><td>${esc(h.user)}</td><td>${esc(h.entity)}</td><td>${esc(h.action)}</td>
          <td>${esc(PARTNER_STATUS[h.status] || h.status)}</td><td class="cfg-ellipsis" title="${esc(h.observation)}">${esc(h.observation)}</td></tr>`).join('')
          : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(hist.length ? 1 : 0, hist.length ? 1 : 0, !hist.length)}<span class="cfg-count">${hist.length
        ? `Displaying 1 - ${hist.length} of ${hist.length}` : 'No data to display'}</span></div></div>`,
    `<button type="button" class="btn split" id="pdMenu"${canAct ? '' : ' disabled'}>Partnership<i></i></button>
     <button type="button" class="btn" id="pdClose">Close</button>`,
    { stacked: true, className: 'cfg-pd-dialog' });
  const refresh = () => { w.close(); onChange(); cfgCompanyPartnershipDetails(id, onChange); };
  $('#pdClose', w.el).onclick = w.close;
  const ITEMS = [['accept', 'Accept', p.status === 'Pending'], ['reject', 'Reject', p.status === 'Pending'], ['request', 'Request', false],
    ['revoke', 'Revoke', p.status === 'Established'], ['reestablish', 'Re-establish', p.status === 'Revoked']];
  const TEXT = {
    accept: ['Accept of partnership', `<p>Please confirm that you accept the partnership request from Company <b>${esc(p.companyName)}</b>.</p>
      <p>By accepting this partnership you are accepting the responsibilities set down for verifiers as per EU MRV Regulation 2015/757 on ships to which the Company will associate you.</p>`],
    reject: ['Reject of partnership', `<p>Please confirm that you reject the partnership request from Company <b>${esc(p.companyName)}</b>.</p>`],
    revoke: ['Revoke of partnership', `<p>Please confirm that you revoke the partnership with Company <b>${esc(p.companyName)}</b>.</p>
      <p>The Company will no longer be able to associate you to its ships.</p>`],
    reestablish: ['Re-establish of partnership', `<p>Please confirm that you re-establish the partnership with Company <b>${esc(p.companyName)}</b>.</p>`],
  };
  $('#pdMenu', w.el).onclick = e => {
    e.stopPropagation();
    if (!canAct) return;
    // Y1: yalnız ortaklığın durumuna uygun seçenekler
    popup(e.currentTarget, ITEMS.filter(([, , on]) => on).map(([k, l]) => `<div class="item" data-go="${k}">${l}</div>`).join(''), go => {
      const it = ITEMS.find(x => x[0] === go); if (!it || !it[2]) return;
      const [title, html] = TEXT[go];
      const c = modal(title, `<div class="cfg-pact">${html}<p>For clarity, you may add an observation to this action.</p>
          <label for="paObs">Observations:</label><textarea id="paObs" rows="3" maxlength="1000"></textarea></div>`,
        '<button type="button" class="btn" id="paYes">Confirm</button><button type="button" class="btn" id="paNo">Close</button>',
        { stacked: true, className: 'cfg-pact-dialog' });
      $('#paNo', c.el).onclick = c.close;
      $('#paYes', c.el).onclick = async () => {
        const obs = $('#paObs', c.el).value.trim(), btn = $('#paYes', c.el); btn.disabled = true;
        try {
          if (go === 'accept' || go === 'reject') await api.answerPartnership(p.id, go === 'accept', obs);
          else await api.verifierPartnershipAction(p.id, go, obs);
          c.close(); toast(`Partnership with ${p.companyName}: ${go === 'accept' ? 'Established' : go === 'reject' ? 'Rejected' : go === 'revoke' ? 'Revoked' : 'Established'}`);
          refresh();
        } catch (err) { btn.disabled = false; toast(err.message || 'Could not update the partnership.'); }
      };
      $('#paObs', c.el).focus();
    });
  };
  $('#pdEdit', w.el).onclick = () => {
    if (CURRENT_ME?.orgRole === 'SaltOkuyucu') return;
    const ew = modal('Observation', `<textarea id="pdObsIn" rows="5" maxlength="1000" class="cfg-obs-input">${esc(p.observation || '')}</textarea>`,
      '<button type="button" class="btn" id="pdObsSave">Save</button><button type="button" class="btn" id="pdObsClose">Close</button>',
      { stacked: true, className: 'annual-fill-dialog' });
    $('#pdObsClose', ew.el).onclick = ew.close;
    $('#pdObsSave', ew.el).onclick = async () => {
      try { await api.setPartnershipObservation(id, $('#pdObsIn', ew.el).value); ew.close(); toast('Observation saved'); refresh(); }
      catch (err) { toast(err.message || 'Could not save the observation.'); }
    };
    $('#pdObsIn', ew.el).focus();
  };
}
function cfgDrawDocs(el, c) {
  return drawServerDocs($('[data-cc-pane="docs"]', el), 'company', c.id, CFG_CAN_WRITE);
}

function openCfgCompany(existing, startTab = 'details') {
  const c = existing ? { ...existing } : { nature: '', number: '', name: '', address: '', city: '', country: '', ppb: '', logo: '',
    contact: { name: '', title: '', jobTitle: '', address: '', phone: '', email: '' } };
  const me = CURRENT_ME || {};
  const row = (id, label, req, input) => `<div class="cfg-row"><label for="${id}">${label}${req ? ' *' : ''}</label><div>${input}</div></div>`;
  const inp = (id, v, extra = '') => `<input id="${id}" value="${esc(v || '')}"${extra}>`;
  const m = modal(existing ? 'Edit Company' : 'Add a new Company', `
    <div class="cfg-head">${field('Company name', c.name)}${field('Nature', c.nature)}${field('Registered by', existing
      ? `${me.fullName || me.userName || ''}${me.email ? ` (${me.email})` : ''}` : '')}${field('Company ID', existing ? c.id : '')}</div>
    <div class="tabs cfg-mtabs"><button class="active" type="button" data-cc-tab="details">Details</button>
      <button type="button" data-cc-tab="partners"${existing ? '' : ' disabled'}>Verifiers partnerships</button>
      <button type="button" data-cc-tab="docs"${existing ? '' : ' disabled'}>Documents</button></div>
    <div data-cc-pane="partners" hidden></div>
    <div data-cc-pane="docs" hidden></div>
    <form id="cfgCoForm" class="cfg-form" data-cc-pane="details" data-nosubmit>
      ${row('ccNature', 'Nature', true, `<select id="ccNature"><option value=""></option>${CFG_NATURES.map(n => `<option${n === c.nature ? ' selected' : ''}>${n}</option>`).join('')}</select>`)}
      <div id="ccSearchRow" hidden>${row('ccSearch', 'Search company', true, `<input id="ccSearch" list="ccDir" placeholder="Type to search…" autocomplete="off">
        <datalist id="ccDir">${CFG_DIRECTORY.map(d => `<option value="${esc(d[1])}">`).join('')}</datalist>`)}</div>
      <div id="ccNumberRow"></div>
      ${row('ccName', 'Name', true, inp('ccName', c.name))}
      ${row('ccAddress', 'Address', true, `<textarea id="ccAddress" rows="3">${esc(c.address)}</textarea>`)}
      ${row('ccCity', 'City', true, inp('ccCity', c.city))}
      ${row('ccCountry', 'Country', true, `<select id="ccCountry"><option value=""></option>${CFG_COUNTRIES.map(n => `<option${n === c.country ? ' selected' : ''}>${n}</option>`).join('')}</select>`)}
      ${row('ccPpb', 'Principal place of business', true, inp('ccPpb', c.ppb))}
      ${row('ccLogo', 'Logo', false, `<div class="cfg-logo"><input id="ccLogo" placeholder="Upload company logo" value="${/^data:image\//.test(c.logo || '') ? 'Company logo' : ''}" readonly>
        ${/^data:image\//.test(c.logo || '') ? `<img class="cfg-logo-img" src="${esc(c.logo)}" alt="Company logo">` : ''}
        <button type="button" class="btn" id="ccBrowse">Browse</button><input type="file" id="ccLogoFile" accept="image/*" hidden></div>`)}
      <div class="section-title">Contact Person</div>
      ${row('ccCName', 'Name', false, inp('ccCName', c.contact.name))}
      ${row('ccCTitle', 'Title', false, inp('ccCTitle', c.contact.title))}
      ${row('ccCJob', 'Job Title', false, inp('ccCJob', c.contact.jobTitle))}
      ${row('ccCAddr', 'Address', false, inp('ccCAddr', c.contact.address))}
      ${row('ccCPhone', 'Telephone', true, inp('ccCPhone', c.contact.phone))}
      ${row('ccCEmail', 'Email', true, inp('ccCEmail', c.contact.email, ' type="email"'))}
      <p class="er-create-error" id="ccErr" role="alert" hidden></p>
    </form>`, '<button type="button" class="btn" id="ccSave">Save</button><button type="button" class="btn" id="ccClose">Close</button>',
    { className: 'cfg-dialog' });
  const el = m.el;
  // Nature: ISM Company / Shipowner → "Search company" alanı + Number zorunlu; diğerleri → arama gizli, Number isteğe bağlı
  const syncNature = () => {
    const n = $('#ccNature', el).value, pre = CFG_PREFILL.includes(n);
    $('#ccSearchRow', el).hidden = !pre;
    const num = $('#ccNumber', el)?.value ?? c.number;
    $('#ccNumberRow', el).innerHTML = row('ccNumber', 'Number', pre, inp('ccNumber', num));
  };
  $('#ccNature', el).onchange = syncNature; syncNature();
  $('#ccSearch', el).oninput = e => {
    const d = CFG_DIRECTORY.find(x => x[1] === e.target.value); if (!d) return;
    $('#ccNumber', el).value = d[0]; $('#ccName', el).value = d[1]; $('#ccAddress', el).value = d[2];
    $('#ccCity', el).value = d[3]; $('#ccCountry', el).value = d[4]; $('#ccPpb', el).value = d[3];
  };
  $('#ccBrowse', el).onclick = () => $('#ccLogoFile', el).click();
  // logo resmi sunucuda (data URL, en fazla 300 KB)
  let logoData = /^data:image\//.test(c.logo || '') ? c.logo : '';
  $('#ccLogoFile', el).onchange = e => {
    const f = e.target.files[0]; if (!f) return;
    if (f.size > 300 * 1024) { toast('The logo is too large (maximum 300 KB).'); return; }
    const rd = new FileReader();
    rd.onload = () => { logoData = rd.result; $('#ccLogo', el).value = f.name; };
    rd.readAsDataURL(f);
  };
  if (!CFG_CAN_WRITE) { $('#ccSave', el).remove(); }
  $('#ccClose', el).onclick = m.close;
  // Sekmeler: Details (Save/Close) · Verifiers partnerships · Documents (yalnız Close)
  const showTab = t => {
    el.querySelectorAll('[data-cc-tab]').forEach(b => b.classList.toggle('active', b.dataset.ccTab === t));
    el.querySelectorAll('[data-cc-pane]').forEach(x => { x.hidden = x.dataset.ccPane !== t; });
    $('#ccSave', el).hidden = t !== 'details';
    if (t === 'partners') cfgDrawPartners(el, c);
    if (t === 'docs') cfgDrawDocs(el, c);
  };
  el.querySelectorAll('[data-cc-tab]').forEach(b => b.onclick = () => { if (!b.disabled) showTab(b.dataset.ccTab); });
  if (existing) showTab(startTab);
  $('#ccSave', el) && ($('#ccSave', el).onclick = async () => {
    const v = id => ($('#' + id, el).value || '').trim();
    const nature = v('ccNature'), pre = CFG_PREFILL.includes(nature);
    const need = [['ccNature', 'Nature'], ...(pre && !existing ? [['ccSearch', 'Search company']] : []), ...(pre ? [['ccNumber', 'Number']] : []), ['ccName', 'Name'], ['ccAddress', 'Address'], ['ccCity', 'City'],
      ['ccCountry', 'Country'], ['ccPpb', 'Principal place of business'], ['ccCPhone', 'Telephone'], ['ccCEmail', 'Email']];
    const miss = need.filter(([id]) => !v(id)).map(([, l]) => l);
    const err = $('#ccErr', el);
    if (miss.length) { err.textContent = 'Please fill in the mandatory fields: ' + miss.join(', '); err.hidden = false; return; }
    const rec = { ...c, nature, number: v('ccNumber'), name: v('ccName'), address: v('ccAddress'),
      city: v('ccCity'), country: v('ccCountry'), ppb: v('ccPpb'), logo: logoData || null,
      contact: { name: v('ccCName'), title: v('ccCTitle'), jobTitle: v('ccCJob'), address: v('ccCAddr'), phone: v('ccCPhone'), email: v('ccCEmail') } };
    const b = $('#ccSave', el); b.disabled = true;
    try {
      if (c.id) await api.updateConfigCompany(c.id, cfgPayload(rec)); else await api.createConfigCompany(cfgPayload(rec));
      await loadCfgCompanies();
      m.close(); renderConfig('companies');
    } catch (ex) { err.textContent = (ex && ex.message) || 'The company could not be saved.'; err.hidden = false; b.disabled = false; }
  });
}

/* Ship > Company (THETIS 7.0.1): "Company responsible for MRV/ETS" ve "… for Fuel EU Maritime" — kapsam başına şirket */
function shipScopeCompany(s, scope) {
  const h = (s._scopeCompanies || []).find(x => x.scope === scope);
  if (!h) return null;
  // H28: kendi Config › Companies kaydı; yoksa sunucunun verdiği künye (şirket kaydı ya da kayıtlı kurum) — doğrulayıcı da görür
  const own = h.mine ? cfgCompanies().find(x => x.name === h.company) : null, d = h.details || {};
  let dc = {}; try { dc = d.contact ? JSON.parse(d.contact) : {}; } catch (e) { dc = {}; }
  const c = own || { nature: d.nature, number: d.number, ppb: d.principalPlaceOfBusiness, address: d.address, city: d.city, country: d.country, registration: d.registration, contact: dc };
  return { holder: h, company: { nature: h.nature || c.nature || (h.mine ? 'ISM Company' : ''), number: c.number || '', name: h.company,
      ppb: c.ppb || '', address: c.address || '', city: c.city || '', country: c.country || '', registration: c.registration || '' },
    contact: { name: '', title: '', jobTitle: '', address: '', email: '', phone: '', ...(c.contact || {}) } };
}
function renderShipCompany(imo, box, s) {
  const canWrite = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  const help = t => ` <span class="feu-help" title="${esc(t)}">?</span>`;
  const section = (scope, title) => {
    const d = shipScopeCompany(s, scope);
    if (!d) return '';
    const c = d.company, k = d.contact;
    return `<div class="sv-title">${title}</div>
      ${feuKv([['Nature', c.nature], null, null, ['Number', c.number], ['Name', c.name], [`Principal place of business${help('Principal place of business of the company')}`, c.ppb],
        ['Address', c.address], ['City', c.city], ['Country', c.country], ['Country of registration', c.registration], null, null,
        [`Ship in Company effect date${help('Date from which the company is responsible for the ship under this legal scope')}`, fmtDMY(d.holder.effectiveDate)], null, null])}
      <div class="sv-title">Contact Person</div>
      ${feuKv([['Name', k.name], ['Title', k.title], ['Job Title', k.jobTitle], ['Address', k.address], ['Email', k.email], ['Telephone', k.phone]])}
      ${d.holder.mine && canWrite ? `<button type="button" class="btn sv-edit" data-sc-edit="${scope}">Edit</button>` : ''}`;
  };
  box.innerHTML = `<div class="ship-verifier ship-company">${section('MrvEts', 'Company responsible for MRV/ETS')}${section('FuelEu', 'Company responsible for Fuel EU Maritime')}</div>`;
  box.querySelectorAll('[data-sc-edit]').forEach(b => b.onclick = () => {
    const scope = b.dataset.scEdit, d = shipScopeCompany(s, scope);
    openFeuCompanyDialog(d, async next => {
      // şirket künyesi Config › Companies kaydına, nitelik geminin o kapsamdaki sorumluluk kaydına (sunucu)
      const cur = cfgCompanies().find(x => x.name === d.company.name);
      const rec = { ...(cur || {}), ...next.company, contact: next.contact, nature: next.company.nature || cur?.nature || 'ISM Company' };
      if (CFG_CAN_WRITE) {
        if (cur) await api.updateConfigCompany(cur.id, cfgPayload(rec)); else await api.createConfigCompany(cfgPayload(rec));
      }
      await api.setShipNature(s._imo || imo, scope, next.company.nature || '', next.company.name || undefined);
      await loadCfgCompanies();
      await loadRealShips(CURRENT_ME);
      renderShipCompany(imo, box, SHIPS.find(x => x._imo === (s._imo || imo)) || s);
    }, 'Company');
  });
}

/* Ship > Verifier (THETIS): MRV/ETS kapsamı için doğrulayıcı seçimi — atama buradan yapılır */
const SV_FIELDS = v => [['Number', v.number], ['Name', v.name], ['Principal place of business', v.principalPlace],
  ['Address', v.address], ['City', v.city], ['Country', v.country],
  ['Registered By', v.registeredBy], ['NAB', v.nab], ['Accreditation Number', v.accreditationNumber]];
const svGrid = v => `<div class="sv-grid">${SV_FIELDS(v || {}).map(([k, x]) => `<span class="k">${k}</span><span class="v" title="${esc(x || '')}">${esc(x || '')}</span>`).join('')}</div>`;
async function renderShipVerifier(imo, box, s) {
  const canWrite = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu' && s._imo;
  const asg = s._assignments || [];
  let verifiers = [];
  if (CURRENT_ME?.workspace === 'Sirket') {
    try { verifiers = (await api.authorizedVerifiers()).verifiers || []; } catch (e) { /* liste boş kalsın */ }
    await loadPartnerships();
  } else if (CURRENT_ME?.workspace === 'Dogrulayici') {
    // doğrulayıcı: kendi kurum künyesi (Config › Verifiers)
    try {
      verifiers = ((await api.configVerifiers()).verifiers || []).map(v => ({ id: v.id, name: v.name, number: v.number, address: v.address, city: v.city,
        country: v.country, principalPlace: v.principalPlaceOfBusiness, nab: v.accreditationBody, accreditationNumber: v.accreditationNumber, registeredBy: v.registeredBy }));
    } catch (e) { /* yok */ }
  }
  if (!box.isConnected) return;
  const current = regime => {
    const a = asg.find(x => x.regime === regime);
    return a ? { assignment: a, v: verifiers.find(x => x.id === a.verifierId) || verifiers.find(x => x.name === a.verifierName) || { name: a.verifierName } }
      : { assignment: null, v: null };
  };
  // MP doğrulayıcıdayken (Submitted to Verifier) o kapsamın doğrulayıcısı değiştirilemez
  const editable = regime => canWrite && fleetHasScope(s, regime === 'FuelEu' ? 'FuelEu' : 'MrvEts') && (s._mpPlans || {})[regime]?.status !== 'Dogrulayicida';
  const section = (title, regime) => `<div class="sv-title">${title}</div>${svGrid(current(regime).v)}
    ${editable(regime) ? `<button type="button" class="btn sv-edit" data-sv-edit="${regime}">Edit</button>` : ''}`;
  box.innerHTML = `<div class="ship-verifier">${section('Verifier for MRV/ETS', 'Mrv')}${section('Verifier for Fuel EU Maritime', 'FuelEu')}</div>`;
  box.querySelectorAll('[data-sv-edit]').forEach(b => b.onclick = () => openShipVerifierEdit(imo, s, b.dataset.svEdit, verifiers, current(b.dataset.svEdit)));
}

function openShipVerifierEdit(imo, s, regime, verifiers, cur) {
  // THETIS: ortaklık kurulmuş (Established) ve seçilen kapsamda akredite doğrulayıcılar
  const partners = new Set((PARTNERSHIPS || []).filter(p => p.status === 'Established' && p.verifierId).map(p => p.verifierId));
  const accredited = v => regime === 'FuelEu' ? (v.regimes || []).includes('FuelEu') : (v.regimes || []).some(r => r === 'Mrv' || r === 'Ets');
  const list = verifiers.filter(v => partners.has(v.id) && accredited(v));
  const label = v => `${v.number ? `${v.number} - ` : ''}${v.name}`;
  const help = 'Select the accredited verifier responsible for the verification of the ship';
  const initial = cur.assignment ? cur.assignment.verifierId : '';
  const m = modal(regime === 'Mrv' ? 'MRV/ETS Verifier' : 'Fuel EU Verifier', `<div class="sv-edit-form">
      <label for="svPick">Verifier <span class="as-help" title="${help}" aria-label="${help}">?</span></label>
      <select id="svPick"><option value="" disabled hidden>Name or number</option><option value="-">-</option>
        ${list.map(v => `<option value="${esc(v.id)}">${esc(label(v))}</option>`).join('')}</select></div>
    <div id="svDetail"></div><p class="er-create-error" id="svErr" role="alert" hidden></p>`,
    '<span><button type="button" class="btn" id="svSave">Save</button><button type="button" class="btn" id="svReset">Reset</button></span><button type="button" class="btn" id="svClose">Close</button>',
    { className: 'mp-xml-dialog sv-dialog' });
  const pick = $('#svPick', m.el);
  const show = () => { $('#svDetail', m.el).innerHTML = svGrid(list.find(v => v.id === pick.value) || null); };
  const reset = () => { pick.value = initial; show(); };
  pick.onchange = show; reset();
  $('#svReset', m.el).onclick = reset;
  $('#svClose', m.el).onclick = m.close;
  $('#svSave', m.el).onclick = async () => {
    const err = $('#svErr', m.el); err.hidden = true;
    const next = pick.value;
    if (!next) { err.textContent = 'Please select a verifier.'; err.hidden = false; return; }
    const b = $('#svSave', m.el); b.disabled = true;
    try {
      if (cur.assignment && cur.assignment.verifierId !== next) await api.unassignVerifier(s._imo, regime);
      if (next !== '-' && (!cur.assignment || cur.assignment.verifierId !== next)) await api.assignVerifier(s._imo, next, regime);
      m.close();
      await loadRealShips(CURRENT_ME);
      renderShipEdit(imo, 'verifier');
    } catch (e) { err.textContent = (e && e.message) || 'Could not save the verifier.'; err.hidden = false; b.disabled = false; }
  };
}

/* Ship > Docs (THETIS): "Documents from previous company" — önceki şirketin (kısmi) emisyon raporları */
async function renderShipDocs(imo, box) {
  box.innerHTML = '<span class="l">loading…</span>';
  let reports = [];
  try { reports = (await api.shipAnnualEmissions(imo)).previousReports || []; } catch (e) { /* boş */ }
  if (!box.isConnected) return;
  box.innerHTML = `<div class="section-title">Documents from previous company</div>
    <table class="grid compact" style="margin-top:6px"><thead><tr><th></th><th>Company</th><th>Document</th>
      <th>Reporting period</th><th>Version</th><th>Status</th></tr></thead>
    <tbody>${reports.length ? reports.map((r, i) => `<tr><td><button type="button" class="btn" data-doc="${i}">Download</button></td>
      <td>${esc(r.company)}</td><td>Partial MRV Emission Report</td><td>${esc(r.period)}</td><td>${esc(r.revision)}</td>
      <td>${esc(erDetailStatus(r.status))}</td></tr>`).join('') : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>`;
  box.querySelectorAll('[data-doc]').forEach(b => b.onclick = () => {
    const r = reports[+b.dataset.doc];
    download(`${imo}-partial-ER-${r.period}.txt`, new Blob([`Partial MRV Emission Report\nShip IMO: ${imo}\nCompany: ${r.company}\n` +
      `Reporting period: ${r.period}\nVersion: ${r.revision}\nStatus: ${erDetailStatus(r.status)}\nTotal CO2eq [t]: ${r.total}\n`], { type: 'text/plain' }));
  });
}

const isPortEmission = v => v.fuels?.length > 0 && v.fuels.every(f => f.category === 'Within port');

function voyageActionsHtml() {
  return `
    <div style="display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:12px">
      <button class="btn dark" data-sv="add">Add Voyage emission</button>
      <button class="btn dark" data-sv="upload">Upload file of voyage emissions</button>
      <input type="file" id="svFile" accept=".csv,text/csv" style="display:none">
    </div>
    <div id="svMsg" class="l" style="margin-top:8px;min-height:16px"></div>`;
}

function emissionsTabHtml(voyages) {
  if (!voyages.length) {
    return `<div style="background:#fcfbe8;border:1px solid #e6e2ac;color:#6b6a32;padding:10px 12px;border-radius:3px">No Voyage emissions have been added</div>`;
  }
  const rec = (v, r) => { const x = (v.records || []).find(c => c.regime === r); return x ? num(x.total) : '—'; };
  const dt = (d, tm) => esc(fmtDMY(d) + (tm ? ' ' + tm : ''));
  const company = (CURRENT_ME && CURRENT_ME.organizationName) || '';
  const body = voyages.map(v => `<tr>
      <td>${esc((v.departureDate || '').slice(0, 4))}</td>
      <td class="l">${esc(portLabel(v.departurePort, v.departurePortName))}</td><td class="l">${dt(v.departureDate, v.departureTime)}</td>
      <td class="l">${esc(portLabel(v.arrivalPort, v.arrivalPortName))}</td><td class="l">${dt(v.arrivalDate, v.arrivalTime)}</td>
      <td>${rec(v, 'Mrv')}</td><td class="l">${esc(company)}</td></tr>`).join('');
  return `<div class="tablewrap"><table class="calc" style="margin-top:10px">
      <thead><tr><th>Reporting period</th><th class="l">Departure</th><th class="l">ATD</th><th class="l">Arrival</th><th class="l">ATA</th><th>CO₂eq emissions [t]</th><th class="l">Company</th></tr></thead>
      <tbody>${body}</tbody></table></div>`;
}
// ISO tarihi (YYYY-MM-DD) → DD-MM-YYYY (THETIS gösterimi)
// Bugün (Türkiye saati; sunucuyla aynı) ve zaman damgasının yerel günü: gece 00:00–03:00 arasında bir önceki gün görünmesin
const todayISO = () => new Date(Date.now() + 3 * 36e5).toISOString().slice(0, 10);
const localDay = v => /T.*(Z|[+-]\d\d:\d\d)$/.test(v || '') ? new Date(new Date(v).getTime() + 3 * 36e5).toISOString().slice(0, 10) : String(v || '').slice(0, 10);
function fmtDMY(d) { d = /T.*(Z|[+-]\d\d:\d\d)$/.test(d || '') ? localDay(d) : d; const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(d || ''); return m ? `${m[3]}-${m[2]}-${m[1]}` : (d || ''); }

function bindShipVoyageTab(imo, tab, box, refresh = () => renderShipTab(imo, tab), knownPorts) {
  const portMode = tab === 'port';
  const msg = $('#svMsg', box);
  const fi = $('#svFile', box);
  $('[data-sv="add"]', box).onclick = () => openVoyageForm(imo, portMode, refresh, knownPorts);
  const upload = $('[data-sv="upload"]', box);
  upload.onclick = () => fi.click();
  fi.onchange = async () => {
    const f = fi.files && fi.files[0]; if (!f) return;
    upload.disabled = true;
    msg.textContent = 'Uploading…';
    try {
      const text = await f.text();
      const r = await api.uploadVoyages(imo, text, 0, false, portMode || undefined);
      msg.innerHTML = `<span class="ok">✓ ${r.created} record(s) uploaded</span>`
        + (r.failed ? ` — ${r.failed} line(s) skipped: ${esc((r.errors || []).slice(0, 3).join('; '))}` : '');
      toast(r.created + ' emission record(s) uploaded');
      if (box.isConnected) await refresh();
    } catch (e) { msg.innerHTML = '<span class="bad">✗ ' + esc((e && e.message) || e) + '</span>'; }
    finally { fi.value = ''; upload.disabled = false; }
  };
}

/* ---- Voyage emissions listesi (THETIS): filtre + Departure/Arrival iki katlı başlık + sayfalama + silme ---- */
const EEA_DEP_CATS = new Set(['EU–EU', 'EU→non-EU', 'Within port']);
const EEA_ARR_CATS = new Set(['EU–EU', 'non-EU→EU', 'Within port']);
const VOYAGE_EMISSION_COLUMNS = [
  { key: 'period', label: 'Reporting period' }, { key: 'departurePort', label: 'Departure port' },
  { key: 'depEea', label: 'Departure EEA Port', value: r => r.depEea ? 'Yes' : '' },
  { key: 'atd', label: 'ATD', value: r => portDateText(r.departureDate, r.departureTime) },
  { key: 'arrivalPort', label: 'Arrival port' }, { key: 'arrEea', label: 'Arrival EEA Port', value: r => r.arrEea ? 'Yes' : '' },
  { key: 'ata', label: 'ATA', value: r => portDateText(r.arrivalDate, r.arrivalTime) },
  { key: 'total', label: 'CO₂eq emissions [m tonnes]' }, { key: 'company', label: 'Company' },
];

function renderVoyageEmissions(imo, box, company) {
  const selectField = (name, label) => `<div class="port-emissions-field">
    <label for="voy-${name}">${label}</label><select id="voy-${name}" name="${name}">${options([])}</select></div>`;
  const dateField = (name, label) => `<div class="port-emissions-field"><label for="voy-${name}From">${label} from</label>
    <div class="port-emissions-range"><input type="date" id="voy-${name}From" name="${name}From">
    <span>to</span><input type="date" name="${name}To" aria-label="${label} to"></div></div>`;
  box.innerHTML = `<section class="port-emissions voyage-emissions">
    <div class="port-emissions-empty" role="status"></div>
    <form class="port-emissions-filters hidden"><div class="port-emissions-fields">
      <div>${selectField('period', 'Reporting Period')}</div>
      <div>${selectField('dep', 'Port of departure')}${dateField('atd', 'ATD')}</div>
      <div>${selectField('arr', 'Port of arrival')}${dateField('ata', 'ATA')}</div>
    </div><div class="port-emissions-search"><button class="btn">Search</button><button type="reset" class="btn">Reset</button></div></form>
    <div class="port-emissions-results hidden">
      <div class="port-emissions-table"><table class="port-emissions-grid voyage-emissions-grid">
        <thead>
          <tr><th scope="col" rowspan="2"><input id="voy-page-selection" type="checkbox" aria-label="Select page rows"></th>
            <th scope="col" rowspan="2">Reporting<br>period</th><th scope="colgroup" colspan="3" class="grp">Departure</th>
            <th scope="colgroup" colspan="3" class="grp">Arrival</th><th scope="col" rowspan="2">Through Ice</th>
            <th scope="col" rowspan="2">CO<sub>2eq</sub> emissions <small>[m tonnes]</small></th><th scope="col" rowspan="2">Company</th></tr>
          <tr><th scope="col">Port</th><th scope="col">EEA Port</th><th scope="col">ATD</th>
            <th scope="col">Port</th><th scope="col">EEA Port</th>
            <th scope="col" aria-sort="ascending"><button type="button" class="port-emissions-sort">ATA ↑</button></th></tr>
        </thead><tbody></tbody>
      </table></div>
      <div class="port-emissions-footer"><div class="port-emissions-page"></div>
        <div class="port-emissions-export"><button type="button" data-export="pdf">PDF</button>
          <button type="button" data-export="xls">XLS</button><button type="button" data-export="csv">CSV</button></div>
        <span class="port-emissions-count" aria-live="polite"></span></div>
    </div>
    <div class="port-emissions-actions"><button class="btn" data-sv="add">Add Voyage emission</button>
      <button class="btn" data-sv="upload">Upload file of voyage emissions</button>
      <button class="btn hidden" id="voy-delete-selected">Delete selected</button><button class="btn hidden" id="voy-delete-all">Delete All</button>
      <input type="file" id="svFile" accept=".csv,text/csv" hidden></div><div id="svMsg" role="status"></div>
  </section>`;

  const root = $('.voyage-emissions', box);
  const form = $('form', root);
  const emptyNotice = $('.port-emissions-empty', root);
  const results = $('.port-emissions-results', root);
  const body = $('tbody', root);
  const pager = $('.port-emissions-page', root);
  const count = $('.port-emissions-count', root);
  const sort = $('.port-emissions-sort', root);
  const selectPage = $('#voy-page-selection', root);
  const deleteSelected = $('#voy-delete-selected', root);
  const deleteAll = $('#voy-delete-all', root);
  const message = $('#svMsg', root);
  const selected = new Set();
  const pageSize = 25;
  let rows = [], filtered = [], filters = {}, page = 1, pages = 1, direction = 1;
  let loading = false, deleting = false, error = '', request = 0;

  const busy = () => deleting || loading;
  const inRange = (date, from, to) => (!from || (date && date >= from)) && (!to || (date && date <= to));
  const sortKey = row => `${row.arrivalDate || ''}T${row.arrivalTime || ''}`;
  const dateCell = (date, time) => `${esc(fmtDMY(date) || '—')}${time ? `<span class="port-emissions-time">${esc(time)}</span>` : ''}`;
  const tick = on => on ? '<span class="port-emissions-eea" role="img" aria-label="EEA port">✓</span>' : '';

  function rowsHtml(list) {
    return list.map(row => `<tr>
      <td><div class="port-emissions-row-actions"><input type="checkbox" data-voy-row="${esc(row.id)}" aria-label="Select voyage ${esc(row.departurePort || '')}"${busy() ? ' disabled' : ''}>
        <button type="button" class="btn split" data-voy-menu="${esc(row.id)}"${busy() ? ' disabled' : ''}>Actions<i></i></button></div></td>
      <td>${esc(row.period || '—')}</td>
      <td>${esc(portLabel(row.departurePort, row.departurePortName) || '—')}</td><td>${tick(row.depEea)}</td><td>${dateCell(row.departureDate, row.departureTime)}</td>
      <td>${esc(portLabel(row.arrivalPort, row.arrivalPortName) || '—')}</td><td>${tick(row.arrEea)}</td><td>${dateCell(row.arrivalDate, row.arrivalTime)}</td>
      <td></td><td>${row.complete === false ? '<span class="voyage-amount-unknown">Amount not known yet</span>' : row.total == null ? '—' : num(row.total)}</td><td>${esc(row.company || '—')}</td>
    </tr>`).join('');
  }

  function syncSelection() {
    const checks = [...body.querySelectorAll('[data-voy-row]')];
    checks.forEach(check => {
      check.checked = selected.has(check.dataset.voyRow);
      check.closest('tr').classList.toggle('sel', check.checked);
    });
    selectPage.disabled = !checks.length || busy();
    selectPage.checked = checks.length > 0 && checks.every(check => check.checked);
    selectPage.indeterminate = !selectPage.checked && checks.some(check => check.checked);
    deleteSelected.disabled = !selected.size || busy();
    deleteAll.disabled = !rows.length || busy();
  }

  function draw(savedId) {
    const hasRows = rows.length > 0;
    emptyNotice.hidden = hasRows;
    emptyNotice.textContent = loading ? 'Loading…' : error || 'No Voyages emissions have been added';
    [form, results, deleteSelected, deleteAll].forEach(element => element.classList.toggle('hidden', !hasRows));
    filtered = rows.filter(row =>
      (!filters.period || String(row.period) === filters.period) && (!filters.dep || row.departurePort === filters.dep) &&
      (!filters.arr || row.arrivalPort === filters.arr) && inRange(row.departureDate, filters.atdFrom, filters.atdTo) &&
      inRange(row.arrivalDate, filters.ataFrom, filters.ataTo))
      .sort((a, b) => direction * sortKey(a).localeCompare(sortKey(b)));
    pages = Math.max(1, Math.ceil(filtered.length / pageSize));
    const savedIndex = savedId ? filtered.findIndex(row => row.id === savedId) : -1;
    if (savedIndex >= 0) page = Math.floor(savedIndex / pageSize) + 1;
    page = Math.max(1, Math.min(pages, page));
    const start = (page - 1) * pageSize;
    const visible = filtered.slice(start, start + pageSize);
    const empty = loading ? 'Loading…' : error || (rows.length ? 'No matching voyage emissions.' : 'No Voyages emissions have been added');
    body.innerHTML = visible.length ? rowsHtml(visible) : `<tr><td colspan="11">${esc(empty)}</td></tr>`;
    pager.innerHTML = pagerHtml(page, pages, !filtered.length || busy());
    $('#pgInput', pager)?.setAttribute('aria-label', 'Page');
    count.textContent = visible.length ? `Displaying ${start + 1} - ${start + visible.length} of ${filtered.length}` : 'Displaying 0 of 0';
    sort.textContent = `ATA ${direction === 1 ? '↑' : '↓'}`;
    sort.closest('th').setAttribute('aria-sort', direction === 1 ? 'ascending' : 'descending');
    root.querySelectorAll('[data-export]').forEach(button => { button.disabled = !filtered.length || loading; });
    syncSelection();
  }

  function resetFilters() {
    form.querySelectorAll('select, input').forEach(input => { input.value = ''; });
    filters = {};
    page = 1;
    selected.clear();
  }

  async function load(savedId) {
    if (!root.isConnected) return;
    if (savedId) resetFilters();
    const id = ++request;
    loading = true;
    draw();
    try {
      const result = await api.shipVoyages(imo);
      if (id !== request || !root.isConnected) return;
      rows = (result.voyages || []).filter(v => !isPortEmission(v)).map(v => {
        const mrv = v.records?.find(r => r.regime === 'Mrv');
        const cat = (v.fuels || []).map(f => f.category).find(c => c !== 'Within port') || v.fuels?.[0]?.category || '';
        return { ...v, company, period: mrv?.period || (v.departureDate || '').slice(0, 4),
          depEea: EEA_DEP_CATS.has(cat), arrEea: EEA_ARR_CATS.has(cat), total: mrv?.total };
      });
      error = '';
      const knownIds = new Set(rows.map(row => row.id));
      for (const sid of selected) if (!knownIds.has(sid)) selected.delete(sid);
      for (const [name, key] of [['period', 'period'], ['dep', 'departurePort'], ['arr', 'arrivalPort']]) {
        const input = form.elements.namedItem(name);
        input.innerHTML = options(uniq([...rows.map(row => String(row[key] ?? '')), input.value].filter(Boolean))
          .sort((a, b) => name === 'period' ? +b - +a : a.localeCompare(b)), input.value);
      }
    } catch (e) {
      if (id !== request || !root.isConnected) return;
      rows = [];
      selected.clear();
      error = `Could not load voyage emissions: ${e.message || e}`;
    } finally {
      if (id === request && root.isConnected) { loading = false; draw(savedId); }
    }
  }

  async function remove(ids) {
    if (!ids.length || busy() || !confirm(`Delete ${ids.length} voyage emission record(s) for this ship?`)) return;
    deleting = true;
    message.textContent = '';
    draw();
    try {
      const result = await api.deleteVoyageEmissions(imo, ids);
      selected.clear();
      await load();
      if (root.isConnected) message.textContent = `${result.deleted} voyage emission record(s) deleted.`;
    } catch (e) { message.textContent = e.message || String(e); }
    finally { if (root.isConnected) { deleting = false; draw(); } }
  }

  form.onsubmit = e => { e.preventDefault(); filters = Object.fromEntries(new FormData(form)); page = 1; selected.clear(); draw(); };
  form.onreset = e => { e.preventDefault(); resetFilters(); draw(); };
  sort.onclick = () => { direction = -direction; page = 1; draw(); };
  selectPage.onchange = () => {
    body.querySelectorAll('[data-voy-row]').forEach(check => {
      if (selectPage.checked) selected.add(check.dataset.voyRow); else selected.delete(check.dataset.voyRow);
    });
    syncSelection();
  };
  body.onchange = e => {
    const row = e.target.dataset.voyRow;
    if (!row) return;
    if (e.target.checked) selected.add(row); else selected.delete(row);
    syncSelection();
  };
  body.onclick = e => {
    const button = e.target.closest('[data-voy-menu]');
    if (!button) return;
    e.stopPropagation();
    const row = rows.find(item => item.id === button.dataset.voyMenu);
    popup(button, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>', action => {
      if (action === 'edit') { if (row) openVoyageForm(imo, false, load, () => [], row); }
      else remove([button.dataset.voyMenu]);
    });
  };
  pager.onclick = e => {
    const action = e.target.dataset.pg;
    if (action === 'refresh') load();
    else if (action) { page = { first: 1, prev: page - 1, next: page + 1, last: pages }[action]; draw(); }
  };
  pager.onchange = e => { page = Math.trunc(Number(e.target.value) || 1); draw(); };
  $('.port-emissions-export', root).onclick = e => {
    const type = e.target.dataset.export;
    if (type === 'csv') exportCsv(VOYAGE_EMISSION_COLUMNS, filtered, `${imo}-voyage-emissions.csv`);
    if (type === 'xls') exportXls(VOYAGE_EMISSION_COLUMNS, filtered, `${imo}-voyage-emissions.xls`);
    if (type === 'pdf') exportPdf(VOYAGE_EMISSION_COLUMNS, filtered, `${imo}-voyage-emissions.pdf`, `Voyage emissions — IMO ${imo}`);
  };
  deleteSelected.onclick = () => remove([...selected]);
  deleteAll.onclick = () => remove(rows.map(row => row.id));
  bindShipVoyageTab(imo, 'voyage', root, load);
  return load();
}

const PORT_ACTIVITIES = ['At berth', 'Movement', 'At anchorage'];
const portDateText = (date, time) => [fmtDMY(date), time].filter(Boolean).join(' ');
const PORT_EMISSION_COLUMNS = [
  { key: 'period', label: 'Reporting period' }, { key: 'port', label: 'Port' }, { key: 'activity', label: 'Activity' },
  { key: 'eea', label: 'EEA Port' }, { key: 'ata', label: 'ATA', value: r => portDateText(r.arrivalDate, r.arrivalTime) },
  { key: 'atd', label: 'ATD', value: r => portDateText(r.departureDate, r.departureTime) },
  { key: 'total', label: 'CO₂eq emissions [m tonnes]' }, { key: 'company', label: 'Company' },
];

function renderPortEmissions(imo, box, company) {
  const selectField = (name, label, values = []) => `<div class="port-emissions-field">
    <label for="port-${name}">${label}</label><select id="port-${name}" name="${name}">${options(values)}</select></div>`;
  const dateField = (name, label) => `<div class="port-emissions-field"><label for="port-${name}From">${label} from</label>
    <div class="port-emissions-range"><input type="date" id="port-${name}From" name="${name}From">
    <span>to</span><input type="date" name="${name}To" aria-label="${label} to"></div></div>`;
  box.innerHTML = `<section class="port-emissions">
    <div class="port-emissions-empty" role="status"></div>
    <form class="port-emissions-filters hidden"><div class="port-emissions-fields">
      <div>${selectField('period', 'Reporting Period')}</div>
      <div>${selectField('port', 'Port')}${selectField('activity', 'Activity', PORT_ACTIVITIES)}</div>
      <div class="port-emissions-dates">${dateField('ata', 'ATA')}${dateField('atd', 'ATD')}</div>
    </div><div class="port-emissions-search"><button class="btn">Search</button><button type="reset" class="btn">Reset</button></div></form>
    <div class="port-emissions-results hidden">
      <div class="port-emissions-table"><table class="port-emissions-grid">
        <thead><tr><th scope="col"><input id="port-page-selection" type="checkbox" aria-label="Select page rows"></th>
        ${PORT_EMISSION_COLUMNS.map(c => c.key === 'ata'
          ? '<th scope="col" aria-sort="ascending"><button type="button" class="port-emissions-sort">ATA ↑</button></th>'
          : c.key === 'total' ? '<th scope="col">CO₂eq emissions <small>[m tonnes]</small></th>'
          : `<th scope="col">${c.label}</th>`).join('')}</tr></thead><tbody></tbody>
      </table></div>
      <div class="port-emissions-footer"><div class="port-emissions-page"></div>
        <div class="port-emissions-export"><button type="button" data-export="pdf">PDF</button>
          <button type="button" data-export="xls">XLS</button><button type="button" data-export="csv">CSV</button></div>
        <span class="port-emissions-count" aria-live="polite"></span></div>
    </div>
    <div class="port-emissions-actions"><button class="btn" data-sv="add">Add Port emission</button>
      <button class="btn" data-sv="upload">Upload file of port emissions</button>
      <button class="btn hidden" id="port-delete-selected">Delete selected</button><button class="btn hidden" id="port-delete-all">Delete All</button>
      <input type="file" id="svFile" accept=".csv,text/csv" hidden></div><div id="svMsg" role="status"></div>
  </section>`;

  const root = $('.port-emissions', box);
  const form = $('form', root);
  const emptyNotice = $('.port-emissions-empty', root);
  const results = $('.port-emissions-results', root);
  const body = $('tbody', root);
  const pager = $('.port-emissions-page', root);
  const count = $('.port-emissions-count', root);
  const sort = $('.port-emissions-sort', root);
  const selectPage = $('#port-page-selection', root);
  const deleteSelected = $('#port-delete-selected', root);
  const deleteAll = $('#port-delete-all', root);
  const message = $('#svMsg', root);
  const selected = new Set();
  const pageSize = 25;
  let rows = [], filtered = [], filters = {}, page = 1, pages = 1, direction = 1;
  let loading = false, deleting = false, error = '', request = 0;

  const inRange = (date, from, to) => (!from || (date && date >= from)) && (!to || (date && date <= to));
  const sortKey = row => `${row.arrivalDate || ''}T${row.arrivalTime || ''}`;
  const dateCell = (date, time) => `${esc(fmtDMY(date) || '—')}${time ? `<span class="port-emissions-time">${esc(time)}</span>` : ''}`;

  function rowsHtml(voyages) {
    return voyages.map(row => `<tr>
      <td><div class="port-emissions-row-actions"><input type="checkbox" data-port-row="${esc(row.id)}" aria-label="Select ${esc(row.port || 'port emission')}"${deleting || loading ? ' disabled' : ''}>
        <button type="button" class="btn split" data-port-menu="${esc(row.id)}"${deleting || loading ? ' disabled' : ''}>Actions<i></i></button></div></td>
      <td>${esc(row.period || '—')}</td><td>${esc(row.port || '—')}</td><td>${esc(row.activity || '—')}</td>
      <td>${row.eea === 'Yes' ? '<span class="port-emissions-eea" role="img" aria-label="EEA port">✓</span>' : esc(row.eea)}</td>
      <td>${dateCell(row.arrivalDate, row.arrivalTime)}</td><td>${dateCell(row.departureDate, row.departureTime)}</td>
      <td>${row.complete === false ? '<span class="voyage-amount-unknown">Amount not known yet</span>' : row.total == null ? '—' : num(row.total)}</td><td>${esc(row.company || '—')}</td>
    </tr>`).join('');
  }

  function syncSelection() {
    const checks = [...body.querySelectorAll('[data-port-row]')];
    checks.forEach(check => {
      check.checked = selected.has(check.dataset.portRow);
      check.closest('tr').classList.toggle('sel', check.checked);
    });
    selectPage.disabled = !checks.length || deleting || loading;
    selectPage.checked = checks.length > 0 && checks.every(check => check.checked);
    selectPage.indeterminate = !selectPage.checked && checks.some(check => check.checked);
    deleteSelected.disabled = !selected.size || deleting || loading;
    deleteAll.disabled = !rows.length || deleting || loading;
  }

  function draw(savedId) {
    const hasRows = rows.length > 0;
    emptyNotice.hidden = hasRows;
    emptyNotice.textContent = loading ? 'Loading…' : error || 'No Port emissions have been added';
    [form, results, deleteSelected, deleteAll].forEach(element => element.classList.toggle('hidden', !hasRows));
    filtered = rows.filter(row =>
      (!filters.period || String(row.period) === filters.period) && (!filters.port || row.port === filters.port) &&
      (!filters.activity || row.activities.includes(filters.activity)) && inRange(row.arrivalDate, filters.ataFrom, filters.ataTo) &&
      inRange(row.departureDate, filters.atdFrom, filters.atdTo))
      .sort((a, b) => direction * sortKey(a).localeCompare(sortKey(b)));
    pages = Math.max(1, Math.ceil(filtered.length / pageSize));
    const savedIndex = savedId ? filtered.findIndex(row => row.id === savedId) : -1;
    if (savedIndex >= 0) page = Math.floor(savedIndex / pageSize) + 1;
    page = Math.max(1, Math.min(pages, page));
    const start = (page - 1) * pageSize;
    const visible = filtered.slice(start, start + pageSize);
    const empty = loading ? 'Loading…' : error || (rows.length ? 'No matching port emissions.' : 'No port emissions have been added.');
    body.innerHTML = visible.length ? rowsHtml(visible) : `<tr><td colspan="9">${esc(empty)}</td></tr>`;
    pager.innerHTML = pagerHtml(page, pages, !filtered.length || deleting || loading);
    $('#pgInput', pager).setAttribute('aria-label', 'Page');
    count.textContent = visible.length ? `Displaying ${start + 1} - ${start + visible.length} of ${filtered.length}` : 'Displaying 0 of 0';
    sort.textContent = `ATA ${direction === 1 ? '↑' : '↓'}`;
    sort.closest('th').setAttribute('aria-sort', direction === 1 ? 'ascending' : 'descending');
    root.querySelectorAll('[data-export]').forEach(button => { button.disabled = !filtered.length || loading; });
    syncSelection();
    if (savedIndex >= 0) body.rows[savedIndex - start]?.scrollIntoView({ block: 'nearest' });
  }

  function resetFilters() {
    form.querySelectorAll('select, input').forEach(input => { input.value = ''; });
    filters = {};
    page = 1;
    selected.clear();
  }

  async function load(savedId) {
    if (!root.isConnected) return;
    if (savedId) resetFilters();
    const id = ++request;
    loading = true;
    draw();
    try {
      const result = await api.shipVoyages(imo);
      if (id !== request || !root.isConnected) return;
      rows = (result.voyages || []).filter(isPortEmission).map(v => {
        const mrv = v.records?.find(r => r.regime === 'Mrv');
        const port = v.arrivalPort || v.departurePort || '';
        const country = v.portCountry || (/^[A-Z]{2}[A-Z0-9]{3}$/.test(port) ? port.slice(0, 2) : '');
        const activities = uniq([v.portActivity, ...v.fuels.map(fuel => fuel.portActivity)]);
        return { ...v, company, country, port, period: mrv?.period || (v.arrivalDate || '').slice(0, 4),
          activities, activity: activities.join(', '), eea: country ? (QC_EU.has(country) ? 'Yes' : 'No') : '—', total: mrv?.total };
      });
      error = '';
      const knownIds = new Set(rows.map(row => row.id));
      for (const id of selected) if (!knownIds.has(id)) selected.delete(id);
      for (const name of ['period', 'port', 'activity']) {
        const input = form.elements.namedItem(name);
        const values = name === 'activity' ? PORT_ACTIVITIES : rows.map(row => row[name]);
        input.innerHTML = options(uniq([...values, input.value]).sort((a, b) => name === 'period' ? +b - +a : a.localeCompare(b)), input.value);
      }
    } catch (e) {
      if (id !== request || !root.isConnected) return;
      rows = [];
      selected.clear();
      error = `Could not load port emissions: ${e.message || e}`;
    } finally {
      if (id === request && root.isConnected) { loading = false; draw(savedId); }
    }
  }

  async function remove(ids) {
    if (!ids.length || deleting || loading || !confirm(`Delete ${ids.length} port emission record(s) for this ship?`)) return;
    deleting = true;
    message.textContent = '';
    draw();
    try {
      const result = await api.deletePortEmissions(imo, ids);
      selected.clear();
      await load();
      if (root.isConnected) message.textContent = `${result.deleted} port emission record(s) deleted.`;
    } catch (e) { message.textContent = e.message || String(e); }
    finally { if (root.isConnected) { deleting = false; draw(); } }
  }

  form.onsubmit = e => {
    e.preventDefault();
    filters = Object.fromEntries(new FormData(form));
    page = 1; selected.clear(); draw();
  };
  form.onreset = e => {
    e.preventDefault();
    resetFilters();
    draw();
  };
  sort.onclick = () => { direction = -direction; page = 1; draw(); };
  selectPage.onchange = () => {
    body.querySelectorAll('[data-port-row]').forEach(check => {
      if (selectPage.checked) selected.add(check.dataset.portRow);
      else selected.delete(check.dataset.portRow);
    });
    syncSelection();
  };
  body.onchange = e => {
    const row = e.target.dataset.portRow;
    if (!row) return;
    if (e.target.checked) selected.add(row); else selected.delete(row);
    syncSelection();
  };
  body.onclick = e => {
    const button = e.target.closest('[data-port-menu]');
    if (!button) return;
    e.stopPropagation();
    const row = rows.find(item => item.id === button.dataset.portMenu);
    popup(button, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>', action => {
      if (action === 'edit') { if (row) openVoyageForm(imo, true, load, knownPorts, row); }
      else remove([button.dataset.portMenu]);
    });
  };
  pager.onclick = e => {
    const action = e.target.dataset.pg;
    if (action === 'refresh') load();
    else if (action) { page = { first: 1, prev: page - 1, next: page + 1, last: pages }[action]; draw(); }
  };
  pager.onchange = e => { page = Math.trunc(Number(e.target.value) || 1); draw(); };
  $('.port-emissions-export', root).onclick = e => {
    const type = e.target.dataset.export;
    if (type === 'csv') exportCsv(PORT_EMISSION_COLUMNS, filtered, `${imo}-port-emissions.csv`);
    if (type === 'xls') exportXls(PORT_EMISSION_COLUMNS, filtered, `${imo}-port-emissions.xls`);
    if (type === 'pdf') exportPdf(PORT_EMISSION_COLUMNS, filtered, `${imo}-port-emissions.pdf`, `Port emissions — IMO ${imo}`);
  };
  deleteSelected.onclick = () => remove([...selected]);
  deleteAll.onclick = () => remove(rows.map(row => row.id));
  const knownPorts = country => country ? uniq(rows.filter(row => row.country === country).map(row => row.port)) : [];
  bindShipVoyageTab(imo, 'port', root, load, knownPorts);
  return load();
}

/* ---- THETIS "Voyage emissions" akışı: çok sekmeli sefer formu + içte Add voyage emissions + iki Save ---- */
const VF_TABS = [['voyage', 'Voyage'], ['sea', 'Time at sea'], ['dist', 'Distance travelled'], ['cargo', 'Cargo and transport work'], ['co2', 'CO₂eq Emissions'], ['ccs', 'CCS and CCU']];
const PORT_CALL_TABS = [['voyage', 'Port call'], ['co2', 'CO₂eq Emissions'], ['ccs', 'CCS and CCU']];
// Ülkeler ve limanlar sunucudaki liman sözlüğünden (UN/LOCODE). Seferin kategorisini (AB içi / dışı) sunucu limanlardan hesaplar.
let VF_COUNTRIES = [];
async function loadPortCountries() {
  if (VF_COUNTRIES.length) return VF_COUNTRIES;
  const r = await api.portCountries();
  VF_COUNTRIES = r.countries.map(x => ({ c: x.code, n: x.isEea ? `${x.name} (EEA State)` : x.name, eea: x.isEea }));
  return VF_COUNTRIES;
}
// "Rotterdam (NLRTM)": sözlükteki liman adıyla; adı bilinmeyen (eski, elle yazılmış) kayıt olduğu gibi
const portLabel = (code, name) => name ? `${name} (${code})` : (code || '');
// liman kutusu: yazdıkça (ülke seçiliyse o ülkede) sözlükten öneri
function bindPortSuggest(input, list, country) {
  let timer = 0, seq = 0;
  input.addEventListener('input', () => {
    clearTimeout(timer);
    const q = input.value.trim();
    if (q.length < 2 || /\([A-Z]{2}[A-Z0-9]{3}\)$/.test(q)) return;
    timer = setTimeout(async () => {
      const mine = ++seq;
      try {
        const r = await api.ports(q, country() || undefined);
        if (mine === seq) list.innerHTML = r.ports.map(x => `<option value="${esc(portLabel(x.locode, x.name))}">${esc(x.country)}${x.isEea ? ' · EEA' : ''}</option>`).join('');
      } catch { /* öneri gelmezse kullanıcı kodu yazabilir */ }
    }, 250);
  });
}
const vfFld = (label, html) => `<div style="display:flex;flex-direction:column;gap:3px"><span class="l">${label}</span>${html}</div>`;
const emissionDraftTotals = totals => `MRV: ${num(totals.mrv) || '—'} m tonnes · ETS: ${num(totals.ets) || '—'} m tonnes · DCS: ${num(totals.dcs)} m tonnes`;

function annualEmissionSummary(totals) {
  const amount = value => value == null ? '—' : `${num(value)} m tonnes`;
  return `MRV: ${amount(totals.mrv)} · ETS: ${amount(totals.ets)} · Fuel EU: —`;
}

// Gemi sayfasındaki Ice Class: "No Ice Class" / boş → buz alanları pasif (THETIS)
const shipHasIceClass = s => { const ice = s ? String(shipParticulars(s).ship.ice || '').trim() : ''; return Boolean(ice) && !/^no ice/i.test(ice); };
// MRV Tüzüğü Ek II: general cargo gemilerinde yük = taşınan deadweight (kütle isteğe bağlı)
const isGeneralCargo = type => /general cargo|genel kargo/i.test(String(type || ''));
// editing: kayıtlı sefer (düzeltme) — form o seferle dolu açılır, kaydedince seferin yeni veri sürümü oluşur
async function openVoyageForm(imo, portMode, refresh, knownPorts = () => [], editing = null) {
  try { await loadPortCountries(); } catch (e) { toast(e?.message || 'The port list could not be loaded.'); return; }
  const ship = SHIPS.find(x => x._imo === imo || x.imo === imo);
  const VF = {
    tab: 'voyage', unlocked: false, dep: { country: '', port: '' }, arr: { country: '', port: '' }, category: '',
    atdDate: '', atdTime: '', ataDate: '', ataTime: '', notes: '', portCountryQuery: '',
    sea: { regular: '', ice: '', anchorage: '' }, dist: { regular: '', ice: '', laden: '' }, cargo: { mass: '', dwt: '' }, emissions: [],
    ice: shipHasIceClass(ship), shipType: ship?.type || '',
  };
  if (editing) {
    try { await prefillVoyageForm(VF, editing, portMode); }
    catch (e) { toast(e?.message || 'The voyage could not be loaded.'); return; }
  }
  const kind = portMode ? 'Port' : 'Voyage';
  // kaydetme / liman hatası formun altında (seferde de, liman kalışında da)
  const saveErrorMarkup = '<p id="vfSaveError" class="port-call-error" role="alert" hidden></p>';
  const m = modal(`${kind} emissions`, `<div id="vfBody"></div>${saveErrorMarkup}`,
    '<button class="btn" id="vfSave">Save</button><button class="btn" id="vfReset">Reset</button><button class="btn" id="vfClose">Close</button>',
    { className: 'voyage-dialog' });
  const year = () => +(portMode ? VF.ataDate : VF.atdDate).slice(0, 4) || new Date().getFullYear();
  const totals = () => { const s = k => VF.emissions.reduce((a, e) => a + (+e[k] || 0), 0); return { mrv: s('mrv'), ets: s('ets'), dcs: s('dcs'), cons: s('amount') }; };
  // seferde limanlar sözlükte bulunup kategori sunucudan gelince emisyon satırı eklenebilir
  const locationReady = () => VF.arr.country && (portMode ? VF.arr.port.trim() && VF.ataDate && VF.atdDate : VF.dep.country && VF.atdDate && VF.category);
  const formTabs = portMode ? PORT_CALL_TABS : VF_TABS;
  const tabsHtml = () => (VF.unlocked ? formTabs : formTabs.slice(0, 1)).map(([k, l]) =>
    `<button data-vt="${k}"${k === VF.tab ? ' class="active"' : ''}>${esc(l)}</button>`).join('');
  const saveError = $('#vfSaveError', m.el);
  function showSaveError(message = '') {
    if (!saveError) { if (message) toast(message); return; }
    saveError.textContent = message;
    saveError.hidden = !message;
    if (message) saveError.scrollIntoView({ block: 'nearest' });
  }

  function render() {
    if (!VF.unlocked && locationReady()) VF.unlocked = true;
    showSaveError();
    const t = totals();
    const summary = VF.tab === 'voyage'
      ? `${num(t.mrv)} <span>m tonnes</span>`
      : VF.tab === 'co2' ? emissionDraftTotals(t)
      : `MRV: ${num(t.mrv)} m tonnes - ETS: ${num(t.ets)} m tonnes - DCS: ${num(t.dcs)} m tonnes`;
    const help = portMode && VF.tab === 'voyage'
      ? ' <span class="port-call-total-help" role="img" title="Total MRV CO₂ equivalent for this port call." aria-label="Total MRV CO₂ equivalent for this port call.">?</span>' : '';
    $('#vfBody').innerHTML = `
      <div class="voyage-total"><span>Total ${kind} CO<sub>2eq</sub> Emissions${help}</span><span class="voyage-total-value">${summary}</span></div>
      <div class="tabs mp-tabs" id="vfTabs">${tabsHtml()}</div>
      <div id="vfTab" class="voyage-tab-panel">${vfTabHtml(VF, t, portMode, knownPorts)}</div>`;
    bind();
  }
  function bind() {
    const tabs = $('#vfTabs');
    tabs.onclick = event => {
      const button = event.target.closest('[data-vt]');
      if (!button || (portMode && VF.tab === button.dataset.vt)) return;
      VF.tab = button.dataset.vt;
      render();
    };
    const on = (id, fn, ev) => { const el = document.getElementById(id); if (el) el[ev || (el.tagName === 'SELECT' || el.type === 'date' || el.type === 'time' ? 'onchange' : 'oninput')] = () => fn(el.value); };
    const unlock = () => { if (!VF.unlocked && locationReady()) render(); };
    // seferde ATA kalkıştan, limanda ATD varıştan önceki bir güne seçilemez
    function syncDateBounds() {
      const atd = document.getElementById('vfAtdD'), ata = document.getElementById('vfAtaD');
      if (!atd || !ata) return;
      const [first, second] = portMode ? [ata, atd] : [atd, ata];
      second.min = VF[portMode ? 'ataDate' : 'atdDate'] || '';
      first.max = VF[portMode ? 'atdDate' : 'ataDate'] || '';
    }
    // iki liman da yazılınca kategori sunucudan (AB içi / dışı); bulunamayan liman açıklamalı uyarı
    let scopeSeq = 0;
    async function refreshScope() {
      if (portMode) return;
      const dep = VF.dep.port.trim(), arr = VF.arr.port.trim(), mine = ++scopeSeq;
      if (!dep || !arr) { VF.category = ''; return; }
      try {
        const r = await api.voyageScope(dep, arr);
        if (mine !== scopeSeq) return;
        VF.category = r.category;
        VF.dep.country = r.departure.countryCode; VF.arr.country = r.arrival.countryCode;
        const depC = document.getElementById('vfDepC'), arrC = document.getElementById('vfArrC');
        if (depC) depC.value = VF.dep.country; if (arrC) arrC.value = VF.arr.country;
        showSaveError();
      } catch (e) {
        if (mine !== scopeSeq) return;
        VF.category = '';
        showSaveError(e?.message || 'The port was not found.');
      }
      unlock();
    }
    const scopeOnChange = id => { const el = document.getElementById(id); if (el) el.addEventListener('change', refreshScope); };
    scopeOnChange('vfDepP'); scopeOnChange('vfArrP');
    on('vfDepC', v => { VF.dep.country = v; unlock(); }); on('vfDepP', v => { VF.dep.port = v; });
    for (const [id, place] of [['Dep', VF.dep], ['Arr', VF.arr]]) {
      const input = document.getElementById(`vf${id}P`), list = document.getElementById(id === 'Arr' && portMode ? 'vfKnownPorts' : `vf${id}Ports`);
      if (input && list && !input.dataset.suggest) { input.dataset.suggest = '1'; bindPortSuggest(input, list, () => place.country); }
    }
    if (portMode && VF.tab === 'voyage') {
      const syncPortTabs = () => {
        const ready = Boolean(locationReady());
        if (VF.unlocked === ready) return;
        VF.unlocked = ready;
        tabs.innerHTML = tabsHtml();
      };
      const syncCountry = value => {
        VF.portCountryQuery = value;
        const query = value.trim().toLowerCase();
        const country = VF_COUNTRIES.find(item => [item.c, item.n, item.n.replace(' (EEA State)', '')].some(name => sameText(name, query)));
        const code = country?.c || '';
        if (VF.arr.country !== code) {
          VF.arr.country = code;
          $('#vfKnownPorts').innerHTML = '';
        }
        syncPortTabs();
      };
      const syncPort = value => { VF.arr.port = value; syncPortTabs(); };
      on('vfArrC', syncCountry, 'oninput'); on('vfArrC', syncCountry, 'onchange');
      on('vfArrP', syncPort, 'oninput'); on('vfArrP', syncPort, 'onchange');
      for (const [id, key] of [['vfAtaD', 'ataDate'], ['vfAtdD', 'atdDate']]) {
        const input = document.getElementById(id);
        const error = document.getElementById(`${id}Error`);
        input.oninput = input.onchange = () => {
          const { valid, badInput, valueMissing } = input.validity;
          VF[key] = valid ? input.value : '';
          const invalid = badInput || (!valid && !valueMissing);
          error.hidden = !invalid;
          if (invalid) input.setAttribute('aria-invalid', 'true');
          else input.removeAttribute('aria-invalid');
          syncPortTabs();
          syncDateBounds();
        };
      }
    } else if (!portMode) {
      on('vfArrC', v => { VF.arr.country = v; unlock(); }); on('vfArrP', v => { VF.arr.port = v; });
      on('vfAtdD', v => { VF.atdDate = v; syncDateBounds(); unlock(); }); on('vfAtaD', v => { VF.ataDate = v; syncDateBounds(); unlock(); });
    }
    on('vfAtdT', v => { VF.atdTime = v; }); on('vfAtaT', v => { VF.ataTime = v; });
    on('vfNotes', v => { VF.notes = v; });
    on('vfSeaR', v => { VF.sea.regular = v; }); on('vfSeaI', v => { VF.sea.ice = v; }); on('vfSeaA', v => { VF.sea.anchorage = v; });
    on('vfDistR', v => { VF.dist.regular = v; }); on('vfDistI', v => { VF.dist.ice = v; }); on('vfDistL', v => { VF.dist.laden = v; });
    const twSet = (id, v) => { const tw = document.getElementById(id); if (tw) tw.textContent = String(Math.round((+v || 0) * vfDistance(VF))); };
    on('vfCargo', v => { VF.cargo.mass = v; twSet('vfTw', v); });
    on('vfDwt', v => { VF.cargo.dwt = v; twSet('vfTwDwt', v); });
    const add = document.getElementById('vfAddEm');
    if (add) add.onclick = () => openAddEmission(VF, year(), () => { VF.tab = 'co2'; render(); }, portMode);
    $('#vfTab').querySelectorAll('[data-em-actions]').forEach(button => {
      button.onclick = event => {
        event.stopPropagation();
        popup(button, '<div class="item" data-go="delete">Delete</div>', () => {
          VF.emissions.splice(+button.dataset.emActions, 1);
          render();
        });
      };
    });
  }
  $('#vfClose').onclick = m.close;
  $('#vfReset').onclick = () => openVoyageForm(imo, portMode, refresh, knownPorts, editing);
  $('#vfSave').onclick = async () => {
    if (portMode && (!VF.arr.country || !VF.arr.port.trim())) { showSaveError('Port and country are required.'); return; }
    if (!portMode && (!VF.dep.country || !VF.arr.country)) { showSaveError('Departure and arrival countries are required.'); return; }
    if (!portMode && (!VF.dep.port.trim() || !VF.arr.port.trim())) { showSaveError('Departure and arrival ports are required.'); return; }
    if (!VF.atdDate || !VF.ataDate) { showSaveError('ATD and ATA dates are required.'); return; }
    const atd = `${VF.atdDate}T${VF.atdTime || '00:00'}`, ata = `${VF.ataDate}T${VF.ataTime || '00:00'}`;
    if (!portMode && ata < atd) { showSaveError('Arrival (ATA) cannot be before departure (ATD).'); return; }
    if (portMode && atd < ata) { showSaveError('Departure from port (ATD) cannot be before arrival at port (ATA).'); return; }
    if (!VF.emissions.length) { showSaveError('Add at least one emission line in the CO₂eq Emissions tab.'); return; }
    if (!portMode && isGeneralCargo(VF.shipType) && !(+VF.cargo.dwt > 0)) { showSaveError('Cargo and transport work: Deadweight carried is mandatory for general cargo ships'); return; }
    showSaveError();
    // kategori (AB içi / dışı) sunucuda limanlardan hesaplanır; liman kalışı ayrıca işaretlenir
    const fuels = VF.emissions.map(e => ({ fuelKey: e.fuelKey, mass: e.amount == null ? null : +e.amount || 0, machine: e.sourceClass || 'Not applicable', redII: Boolean(e.redII),
      category: e.berth ? 'Within port' : undefined, portActivity: portMode ? e.portActivity : undefined }));
    const activities = uniq(fuels.map(fuel => fuel.portActivity));
    const btn = $('#vfSave'); btn.disabled = true;
    let created;
    const body = {
      departurePort: portMode ? VF.arr.port.trim() : VF.dep.port.trim(), arrivalPort: VF.arr.port.trim(), portStay: portMode || undefined,
      departureDate: VF.atdDate, arrivalDate: VF.ataDate,
      departureTime: VF.atdTime || undefined, arrivalTime: VF.ataTime || undefined,
      portActivity: activities.length === 1 ? activities[0] : undefined, portCountry: portMode ? VF.arr.country : undefined,
      distanceNm: vfDistance(VF) || undefined,
      seaHours: ((+VF.sea.regular || 0) + (VF.ice ? +VF.sea.ice || 0 : 0) + (+VF.sea.anchorage || 0)) || undefined,
      etsYear: year(), iceClass: VF.ice, fuels,
    };
    try {
      if (editing) {
        // düzeltmenin gerekçesi (isteğe bağlı) denetim izine yazılır; vazgeçilirse kaydedilmez
        const reason = await askCorrectionReason();
        if (reason === null) { btn.disabled = false; return; }
        created = await api.updateVoyage(imo, editing.id, { ...body, dataVersion: editing.dataVersion, reason: reason || undefined });
      } else created = await api.recordVoyage(imo, body);
    } catch (e) {
      showSaveError(e?.message || 'Could not be saved.');
      btn.disabled = false;
      return;
    }
    m.close();
    if (portMode || editing) await refresh(created.id);
    else refresh();
    toast(editing ? (portMode ? 'Port emission corrected' : 'Voyage corrected') : portMode ? 'Port emission saved' : 'Voyage saved');
  };
  render();
}

// Düzeltme formu: kayıtlı seferin değerleri; satırların emisyonu sunucunun hesabı (seferin tarihindeki kural sürümü), ekran hesaplamaz
async function prefillVoyageForm(VF, v, portMode) {
  const label = (code, name) => portLabel(code, name) || code || '';
  Object.assign(VF, {
    unlocked: true, atdDate: v.departureDate || '', atdTime: v.departureTime || '', ataDate: v.arrivalDate || '', ataTime: v.arrivalTime || '',
    sea: { regular: v.seaHours ?? '', ice: '', anchorage: '' }, dist: { regular: v.distanceNm ?? '', ice: '', laden: '' },
    ice: v.iceClass ?? VF.ice,
  });
  if (portMode) {
    const country = v.portCountry || String(v.arrivalPort || '').slice(0, 2);
    VF.arr = { country, port: label(v.arrivalPort, v.arrivalPortName) };
    VF.portCountryQuery = VF_COUNTRIES.find(item => item.c === country)?.n || country;
  } else {
    const scope = await api.voyageScope(v.departurePort, v.arrivalPort);
    VF.dep = { country: scope.departure.countryCode, port: label(v.departurePort, v.departurePortName) };
    VF.arr = { country: scope.arrival.countryCode, port: label(v.arrivalPort, v.arrivalPortName) };
    VF.category = scope.category;
  }
  const fuels = v.fuels || [];
  const etsYear = +String(portMode ? v.arrivalDate : v.departureDate).slice(0, 4);
  // miktarı bilinen satırlar sunucuda hesaplanır; bilinmeyen satır hesapsız (boş) kalır
  const known = fuels.filter(f => f.mass != null);
  const calc = known.length ? await api.computeEmissions(known.map(f => ({ fuelKey: f.fuelKey, mass: +f.mass, machine: f.machine,
    category: f.category, redII: Boolean(f.redII) })), etsYear, Boolean(VF.ice), v.arrivalDate) : { lines: [] };
  const none = { mrv: { co2: null, ch4: null, n2o: null, co2e: null }, ets: { co2e: null }, dcs: null };
  VF.emissions = fuels.map(f => {
    const line = f.mass == null ? none : calc.lines[known.indexOf(f)], gas = line.mrv;
    return { report: 'Fuel Consumption', fuelKey: f.fuelKey, fuelLabel: FUEL_TYPES[f.fuelKey]?.label || f.fuelKey, sourceType: '',
      sourceClass: f.machine, sourceClassLabel: f.machine === 'Not applicable' ? f.machine : (VOYAGE_EMISSION_CLASSES.find(([, key]) => key === f.machine) || [])[0], sourceName: '',
      // seferde rıhtımda yakılan satır (API / dosyayla girilmiş) düzeltmede de rıhtım satırı kalır
      berth: !portMode && f.category === 'Within port',
      amount: f.mass == null ? null : +f.mass, unit: 't', category: f.category, activity: portMode ? f.portActivity || '' : f.category, portActivity: f.portActivity || undefined,
      redII: Boolean(f.redII), lcv: '', diff: '', ef: 'Default', co2: gas.co2, ch4: gas.ch4, n2o: gas.n2o, co2e: gas.co2e,
      mrv: gas.co2e, ets: line.ets.co2e, dcs: line.dcs };
  });
}
// Düzeltmenin gerekçesi (isteğe bağlı): kaydet → metin, vazgeç / kapat → null
function askCorrectionReason() {
  return new Promise(resolve => {
    const w = modal('Correction', `<div class="voyage-form-field"><label for="vfReason">Reason for the correction</label>
        <input id="vfReason" type="text" maxlength="500" autocomplete="off"></div>
      <p class="voyage-correction-note">The previous values, the reason and your user name are kept in the audit trail. The earlier calculations stay unchanged and are no longer current.</p>`,
      '<button class="btn" id="vfReasonOk">Save</button><button class="btn" id="vfReasonCancel">Cancel</button>', { stacked: true, className: 'voyage-correction-dialog' });
    let done = false;
    const finish = value => { if (done) return; done = true; resolve(value); };
    const close = w.close;
    w.close = () => { close(); finish(null); };
    $('.modal-x', w.el).onclick = w.close;
    w.el.addEventListener('click', event => { if (event.target === w.el) finish(null); });
    $('#vfReasonCancel', w.el).onclick = w.close;
    $('#vfReasonOk', w.el).onclick = () => { const value = $('#vfReason', w.el).value.trim(); finish(value); close(); };
    $('#vfReason', w.el).onkeydown = event => { if (event.key === 'Enter') $('#vfReasonOk', w.el).click(); };
    $('#vfReason', w.el).focus();
  });
}

function vfVoyageHtml(VF, portMode, knownPorts) {
  const countries = (selected, prompt) => `<option value="">Select ${prompt.toLowerCase()}</option>`
    + VF_COUNTRIES.map(x => `<option value="${x.c}"${x.c === selected ? ' selected' : ''}>${esc(x.n)}</option>`).join('');
  const portField = (id, direction, place) => {
    const portLabel = direction ? `Port of ${direction}` : 'Port';
    const countryLabel = direction ? `Country of ${direction}` : 'Port country';
    return `<div class="voyage-form-field">
    <label for="vf${id}P">${portLabel} *</label>
    <div class="voyage-port-fields">
      <select id="vf${id}C" aria-label="${countryLabel}" required>${countries(place.country, countryLabel)}</select>
      <input id="vf${id}P" type="text" list="vf${id}Ports" value="${esc(place.port)}" placeholder="Smart search on ${portLabel.toLowerCase()}" autocomplete="off">
      <datalist id="vf${id}Ports"></datalist>
    </div>
  </div>`;
  };
  // seferde ATA ≥ ATD, limanda ATD ≥ ATA: takvim önceki günleri seçtirmez
  const bounds = id => {
    const before = portMode ? 'Ata' : 'Atd';
    const other = id === before ? (portMode ? VF.atdDate : VF.ataDate) : (portMode ? VF.ataDate : VF.atdDate);
    return other ? (id === before ? ` max="${esc(other)}"` : ` min="${esc(other)}"`) : '';
  };
  const dateField = (id, label, date, time) => `<div class="voyage-form-field">
    <label for="vf${id}D">${label} *</label>
    <div class="voyage-date-fields">
      <input id="vf${id}D" type="date" value="${esc(date)}"${bounds(id)}${portMode ? ` aria-describedby="vf${id}DError"` : ''} required>
      <input id="vf${id}T" type="time" value="${esc(time)}" aria-label="${label} time">
      ${portMode ? `<small class="port-call-error" id="vf${id}DError" aria-live="polite" hidden>Enter a valid ${label} date.</small>` : ''}
    </div>
  </div>`;
  const reporter = CURRENT_ME?.fullName || CURRENT_ME?.userName || '—';
  const company = CURRENT_ME?.organizationName || '—';
  // MRV: kalkış ve varış saatleri UTC (AB 2016/1927 şablonları)
  const departure = dateField('Atd', 'ATD (UTC)', VF.atdDate, VF.atdTime);
  const arrival = dateField('Ata', 'ATA (UTC)', VF.ataDate, VF.ataTime);
  const placeFields = portMode ? `<div class="voyage-form-field">
    <label for="vfArrP">Port *</label><div class="voyage-port-fields">
      <input id="vfArrC" list="vfPortCountries" aria-label="Port country" value="${esc(VF.portCountryQuery)}" placeholder="Smart search on Country" autocomplete="off" required>
      <datalist id="vfPortCountries">${options(VF_COUNTRIES.map(item => item.n), null, true)}</datalist>
      <input id="vfArrP" list="vfKnownPorts" value="${esc(VF.arr.port)}" placeholder="Smart search on port" autocomplete="off" required>
      <datalist id="vfKnownPorts"></datalist>
    </div></div>`
    : portField('Dep', 'departure', VF.dep) + portField('Arr', 'arrival', VF.arr);
  return `<div class="${portMode ? 'port-call-fields' : 'voyage-form-grid'}">
    ${placeFields}
    ${portMode ? arrival + departure : departure + arrival}
  </div>
  <div class="voyage-form-notes">
    <label for="vfNotes">Additional notes</label>
    <textarea id="vfNotes" rows="2">${esc(VF.notes)}</textarea>
  </div>
  <dl class="voyage-form-meta">
    <div><dt>Date of record</dt><dd>(Manual entry)</dd></div>
    <div><dt>Reporter</dt><dd>${esc(reporter)}</dd></div>
    <div><dt>Company</dt><dd>${esc(company)}</dd></div>
  </dl>`;
}

function emissionsDraftHtml(emissions, totals, mode = 'voyage') {
  const activityColumn = mode === 'port' ? 'Port activity' : mode === 'annual' ? 'Activity' : '';
  const rows = emissions.map((row, index) => {
    const sourceClass = row.sourceClassLabel || row.sourceClass;
    const source = [row.sourceType, sourceClass && `(${sourceClass})`, row.sourceName].filter(Boolean).join(' ') || '—';
    const activity = mode === 'annual' ? annualActivityLabel(row) : row.portActivity || row.activity;
    const action = mode === 'annual' && !row.manual && !row.sourceKey ? ''
      : `<button type="button" class="btn split" data-em-actions="${index}">Actions<i></i></button>`;
    return `<tr>
      <td>${action}</td>
      <td><span class="voyage-draft-report" title="${esc(row.report)}">${esc(row.report)}</span></td>
      <td>${esc(row.fuelLabel || FUEL_TYPES[row.fuelKey]?.label || row.fuelKey)}</td>
      <td><span class="voyage-draft-source" title="${esc(source)}">${esc(source)}</span></td>
      <td class="voyage-draft-number">${row.amount == null ? '<span class="voyage-amount-unknown">Not known yet</span>' : num(row.amount)}</td>${activityColumn ? `<td>${esc(activity)}</td>` : ''}
      <td>${esc(row.diff)}</td><td>${esc(row.ef)}</td>
      <td class="voyage-draft-number">${row.mrv == null ? '—' : num(row.mrv)}</td>
    </tr>`;
  }).join('');
  return `<div class="voyage-draft-emissions${activityColumn ? ` ${mode}-draft-emissions` : ''}">
    <div class="voyage-draft-table"><table class="voyage-draft-grid">
      <thead><tr><th scope="col" aria-label="Actions"></th><th scope="col">Report</th><th scope="col">Fuel Type</th>
        <th scope="col">Emissions source</th><th scope="col" class="voyage-draft-number">Amount <span>[m tonnes]</span></th>
        ${activityColumn ? `<th scope="col">${activityColumn}</th>` : ''}
        <th scope="col">Differentiating criteria</th><th scope="col">Emission factors</th>
        <th scope="col" class="voyage-draft-number">CO₂eq emissions <span>[m tonnes]</span></th></tr></thead>
      <tbody>${rows || `<tr><td colspan="${activityColumn ? 9 : 8}">No records found!</td></tr>`}</tbody>
    </table></div>
    <div class="voyage-draft-summary">
      <button type="button" class="btn" id="vfAddEm">Add emissions</button>
      <dl class="voyage-draft-totals">
        <div><dt>Total consumption</dt><dd>${num(totals.cons)} m tonnes</dd></div>
        <div><dt>Total CO₂eq Emissions</dt><dd>${mode === 'annual' ? annualEmissionSummary(totals) : emissionDraftTotals(totals)}</dd></div>
      </dl>
    </div>
  </div>`;
}

const VF_NO_ICE = 'The ship has no ice class (Ship page › Ice Class).';
const vfDistance = VF => (+VF.dist.regular || 0) + (VF.ice ? +VF.dist.ice || 0 : 0);
function vfTabHtml(VF, t, portMode, knownPorts) {
  const nIn = (id, val) => `<input id="${id}" type="number" min="0" step="any" value="${esc(val)}" style="max-width:160px">`;
  const grid = inner => `<div style="display:grid;grid-template-columns:1fr 1fr;gap:12px 24px">${inner}</div>`;
  switch (VF.tab) {
    case 'voyage':
      return vfVoyageHtml(VF, portMode, knownPorts);
    case 'sea': {
      const fields = [
        ['vfSeaR', 'Regular navigation', VF.sea.regular],
        ['vfSeaI', 'Through Ice', VF.ice ? VF.sea.ice : '', !VF.ice],
        ['vfSeaA', 'At anchorage', VF.sea.anchorage],
      ];
      return `<div class="voyage-sea-fields">${fields.map(([id, label, value, off]) => `
        <label for="${id}">${label}</label>
        <input id="${id}" type="number" min="0" step="any" value="${esc(value)}" aria-describedby="${id}Unit"${off ? ` disabled title="${VF_NO_ICE}"` : ''}>
        <span id="${id}Unit">hours</span>`).join('')}</div>`;
    }
    case 'dist':
      return `<div class="voyage-sea-fields">
        <label for="vfDistR">Regular navigation</label>
        <input id="vfDistR" type="number" min="0" step="any" value="${esc(VF.dist.regular)}" aria-describedby="vfDistRUnit"><span id="vfDistRUnit">n mile</span>
        <label for="vfDistI">Through Ice</label>
        <input id="vfDistI" type="number" min="0" step="any" value="${esc(VF.ice ? VF.dist.ice : '')}" aria-describedby="vfDistIUnit"${VF.ice ? '' : ` disabled title="${VF_NO_ICE}"`}><span id="vfDistIUnit">n mile</span>
        <span class="voyage-sea-label">On laden voyage</span>
        <span class="voyage-help" role="img" aria-label="Help" title="Distance travelled while the ship carries cargo.">?</span><span></span>
      </div>`;
    case 'cargo': {
      const tw = v => Math.round((+v || 0) * vfDistance(VF));
      const gc = isGeneralCargo(VF.shipType);
      const dwt = gc ? `
        <label for="vfDwt">Cargo (deadweight carried)*</label>
        <input id="vfDwt" type="number" min="0" step="any" value="${esc(VF.cargo.dwt)}" aria-describedby="vfDwtUnit"><span id="vfDwtUnit">m tonnes</span>` : '';
      const twDwt = gc ? `
        <span class="voyage-sea-label">Transport work (deadweight)</span>
        <output id="vfTwDwt">${tw(VF.cargo.dwt)}</output><span>m tonnes · n miles</span>` : '';
      return `<div class="voyage-sea-fields voyage-cargo-fields">${dwt}
        <label for="vfCargo">Cargo (mass)${gc ? '' : '*'}</label>
        <input id="vfCargo" type="number" min="0" step="any" value="${esc(VF.cargo.mass)}" aria-describedby="vfCargoUnit"><span id="vfCargoUnit">m tonnes</span>${twDwt}
        <span class="voyage-sea-label">Transport work (mass)</span>
        <output id="vfTw">${tw(VF.cargo.mass)}</output><span>m tonnes · n miles</span>
      </div>`;
    }
    case 'co2': return emissionsDraftHtml(VF.emissions, t, portMode ? 'port' : 'voyage');
    case 'ccs': return '<div class="placeholder">CCS and CCU — not implemented yet.</div>';
    default: return '';
  }
}

const VOYAGE_EMISSION_FUELS = [
  ['BioLNG', 'BIO LNG (BIO_LNG)'], ['Biodiesel', 'BIO_DIESEL (BIO_DIESEL)'], ['BIO_H2', 'BIO_H2 (BIO_H2)', null],
  ['BIO_METHANOL', 'Bio_methanol (BIO_METHANOL)', null], ['MDO', 'Diesel oil (MDO)'], ['eLNG', 'E LNG (E_LNG)'],
  ['E-DME', 'E-DME (E-DME)', null], ['E_H2', 'E_H2 (E_H2)', null], ['E_LPG', 'E_LPG (E_LPG)', null],
  ['E_NH3', 'E_NH3 (E_NH3)', null], ['ETHANOL', 'Ethanol (ETHANOL)', null], ['MGO', 'Gas oil (MGO)', 'MDO'],
  ['H2', 'H2 (H2)', null],
];
const VOYAGE_EMISSION_CLASSES = [
  ['Boilers', 'Not applicable'], ['LNG Diesel (dual fuel slow speed)', 'LNG Diesel (dual-fuel, slow-speed)'],
  ['LNG LBSI', 'LBSI'], ['LNG Otto (dual fuel medium speed)', 'LNG Otto (dual-fuel, medium-speed)'],
  ['LNG Otto (dual fuel slow speed)', 'LNG Otto (dual-fuel, slow-speed)'], ['Lean-Burn Spark-Ignited', 'LBSI'],
  ['Not applicable', 'Not applicable'],
];
const PORT_EMISSION_CRITERIA = ['Cargo heating', 'On ballast', 'On laden', 'Outer most region', 'Sailing in Ice'];
// Sefer ayrıştırma ölçütleri gemi tipine bağlı (THETIS): oil tanker → dynamic positioning + cargo heating, chemical → cargo heating
function voyageCriteria(VF) {
  const t = String(VF?.shipType || '').toLowerCase();
  const out = ['On ballast', 'On laden', 'Outer most region'];
  if (/chemical|kimyasal/.test(t)) out.push('Cargo heating');
  else if (/oil|petrol/.test(t)) out.push('Cargo heating', 'Dynamic positioning');
  if (VF?.ice) out.push('Sailing in Ice');
  return out.sort();
}
// Hacimle girişte varsayılan yoğunluk [m tonnes / m³] — kullanıcı değiştirebilir
const FUEL_DENSITY = { HFO: 0.98, LFO: 0.94, MDO: 0.89, MGO: 0.85, LNG: 0.45, BioLNG: 0.45, eLNG: 0.45, LPGb: 0.58, LPGp: 0.51,
  Methanol: 0.796, BIO_METHANOL: 0.796, ETHANOL: 0.789, HVO: 0.78, Biodiesel: 0.88, ediesel: 0.84 };
const VOLUME_UNIT = 'm³';

// Save adds a draft row. The voyage is persisted from the enclosing form.
function openAddEmission(VF, year, onAdd, portMode, annualMode = false, editing = null) {
  const defaults = Object.entries(FUEL_TYPES).map(([key, factor]) => [key, { label: factor.label, fuelKey: key }]);
  const preferred = new Map(VOYAGE_EMISSION_FUELS.map(([key, label, fuelKey = key]) => [key, { label, fuelKey }]));
  const fuels = new Map([...preferred, ...defaults.filter(([key]) => !preferred.has(key))]);
  const fuelOpts = [...fuels].map(([key, choice]) => `<option value="${esc(key)}"${choice.fuelKey ? '' : ' disabled'}>${esc(choice.label)}</option>`).join('');
  const srcTypes = ['Main engine', 'Auxiliary engine', 'Boiler', 'Gas turbine', 'Inert gas generator', 'Other'];
  const amountUnit = 'm tonnes';
  const criteriaOptions = portMode ? PORT_EMISSION_CRITERIA : voyageCriteria(VF);
  const sourceType = `<div><input id="emType" list="emSourceTypes" autocomplete="off"><datalist id="emSourceTypes">${options(srcTypes, null, true)}</datalist></div>`;
  const sourceClass = '<div><input id="emClass" list="emSourceClasses" autocomplete="off"><datalist id="emSourceClasses"></datalist></div>';
  const report = `<span class="voyage-emission-report" role="group" aria-label="Report">
    <label><input type="radio" name="emRep" value="Fuel Consumption" checked> Fuel Consumption</label>
    <label><input type="radio" name="emRep" value="Direct Emissions"${annualMode ? ' disabled' : ''}> Direct Emissions</label></span>`;
  const activity = `<span class="port-activity-options" role="group" aria-label="Port activity">
    <label><input type="radio" name="emPortActivity" value="At berth"> At Berth</label>
    <label><input type="radio" name="emPortActivity" value="Movement"> Movement</label></span>`;
  const criteria = !annualMode ? `<details id="emCriteria" class="emission-criteria">
    <summary aria-label="Differentiating criteria"><span id="emCriteriaText"></span></summary>
    <div class="emission-criteria-options">${criteriaOptions.map(label => `<label><input type="checkbox" value="${esc(label)}"> ${esc(label)}</label>`).join('')}</div>
  </details>` : '<input id="emDiff">';
  const fields = [
    ['', 'Report *', report],
    ['emFuel', 'Fuel type *', `<select id="emFuel"><option value=""></option>${fuelOpts}</select>`],
    ['emType', 'Emission Source Type', sourceType, '',
      '<button type="button" class="btn voyage-emission-action" disabled>Select Emission Source From MP</button>'],
    ['emClass', 'Emission Source Class', sourceClass],
    ['emName', 'Emission Source Name', '<input id="emName">'],
    ['emAmt', 'Amount *', '<input id="emAmt" type="number" min="0" step="any" aria-describedby="emAmtUnit">', amountUnit,
      `<select id="emAmtUnit" class="voyage-emission-unit-select" aria-label="Amount unit"><option>${amountUnit}</option><option>${VOLUME_UNIT}</option></select>`],
    // sefer / liman kaydında miktar henüz bilinmeyebilir (boş ≠ 0): kayıt hesaplanmaz, dönemin raporu gönderilemez
    ...(annualMode ? [] : [['emUnknown', 'Amount not known yet', '<input id="emUnknown" type="checkbox">']]),
    ['emDens', 'Density *', '<input id="emDens" type="number" min="0" step="any" aria-describedby="emDensUnit">', 'm tonnes/m³'],
    ...(portMode ? [['', 'Port activity *', activity]] : []),
    ...(annualMode ? [['emAnnualActivity', 'Activity *', `<select id="emAnnualActivity">${options(SCOPE_CATEGORIES)}</select>`],
      ['emAnnualPortActivity', 'Port activity', '<select id="emAnnualPortActivity"><option value=""></option><option>At berth</option><option>Movement</option></select>']] : []),
    ['emLcv', 'LCV', '<input id="emLcv" type="number" step="any" aria-describedby="emLcvUnit">', 'MJ/g'],
    [annualMode ? 'emDiff' : '', 'Differentiating criteria', criteria],
    ['', 'Emission Factors', '<span>Default</span>', '',
      '<button type="button" class="btn voyage-emission-action" disabled>Edit EFs</button>'],
  ];
  const form = `<div class="voyage-emission-fields">${fields.map(([id, label, control, unit, side]) => `<div class="voyage-emission-field"${id === 'emAnnualPortActivity' || id === 'emDens' ? ' hidden' : ''}>
        ${id ? `<label for="${id}">${label}</label>` : `<span class="voyage-emission-label">${label}</span>`}${control}
        ${side || (unit ? `<span class="voyage-emission-unit" id="${id}Unit">${unit}</span>` : '')}</div>`).join('')}</div>`;
  const body = `${form}<div id="emCalc" class="voyage-emission-result"></div>`;
  const m2 = modal(annualMode ? `${editing ? 'Edit' : 'Add'} annual emissions` : portMode ? 'Add port emissions' : 'Add voyage emissions', body,
    '<button class="btn" id="emSave">Save</button><button class="btn" id="emClose">Close</button>',
    { stacked: true, className: 'voyage-emissions-dialog' });
  const control = id => $(`#${id}`, m2.el);
  const annualActivity = control('emAnnualActivity');
  const annualPortActivity = control('emAnnualPortActivity');
  const save = control('emSave');
  const fuelInput = control('emFuel');
  const classInput = control('emClass');
  const classList = control('emSourceClasses');
  const criteriaMenu = control('emCriteria');
  const criteriaChecks = criteriaMenu ? [...criteriaMenu.querySelectorAll('input')] : [];
  const activities = [...m2.el.querySelectorAll('input[name="emPortActivity"]')];
  const unitInput = control('emAmtUnit');
  const unknownInput = control('emUnknown');
  const densInput = control('emDens');
  const fuelFields = ['emType', 'emClass', 'emName', 'emAmt', 'emAmtUnit', 'emDens', 'emLcv'].map(control).concat(activities, criteriaChecks);
  if (annualMode) fuelFields.push(control('emDiff'));
  const byVolume = () => unitInput.value === VOLUME_UNIT;
  if (annualActivity) fuelFields.push(annualActivity);
  const activityValue = () => activities.find(input => input.checked)?.value;
  const criteriaValue = () => criteriaChecks.filter(input => input.checked).map(input => input.value).join(', ');
  const selectedFuel = () => fuels.get(fuelInput.value);
  const allowedClasses = () => FUEL_TYPES[selectedFuel()?.fuelKey]?.methane
    ? VOYAGE_EMISSION_CLASSES.filter(([label]) => label !== 'Boilers') : VOYAGE_EMISSION_CLASSES;
  function calculate() {
    // seferin kategorisi sunucudan (liman sözlüğü); liman kalışı "Within port"
    const category = annualMode ? annualActivity.value : portMode ? 'Within port' : VF.category;
    const choice = selectedFuel();
    const fuel = choice?.fuelKey;
    // boş miktar girilmemiş demektir; 0 ölçülmüş sıfırdır; "bilinmiyor" işaretliyse miktar yok (null)
    const unknown = Boolean(unknownInput?.checked);
    const raw = control('emAmt').value.trim();
    const entered = +raw || 0;
    const hasAmount = unknown || (raw !== '' && (!byVolume() || +densInput.value > 0));
    const mass = unknown ? null : byVolume() ? entered * (+densInput.value || 0) : entered;
    const enteredClass = classInput.value.trim();
    const classes = allowedClasses();
    const match = classes.find(([label]) => sameText(label, enteredClass)) || classes.find(([, key]) => sameText(key, enteredClass));
    const invalidClass = enteredClass && !match;
    const mach = match?.[1] || 'Not applicable';
    return { fuel, mass, mach, category, invalidClass, unknown, hasAmount, fuelLabel: choice?.label, sourceClassLabel: match?.[0] };
  }
  // önizleme SUNUCUDAN: faaliyet tarihinde yürürlükteki kural sürümünün değerleriyle (kayıttaki hesapla aynı); ekran hesap yapmaz
  const previewDate = () => (VF && (VF.ataDate || VF.atdDate)) || `${year}-12-31`;
  let preview = null, previewFor = '', previewSeq = 0, previewTimer = 0;
  const previewIce = () => Boolean(!annualMode && VF && VF.ice);   // seferin buz sınıfı ETS'de (kayıtta da aynı)
  const previewKey = c => JSON.stringify([c.fuel, c.mass, c.mach, c.category, previewDate(), previewIce()]);
  const zero = { co2: 0, ch4: 0, n2o: 0, co2e: 0 };
  function drawPreview(line, unknown = false) {
    if (unknown) {
      control('emCalc').innerHTML = '<p class="voyage-emission-rule">Not calculated: the amount is not known yet. Enter it later with Actions › Edit; until then the report of this period cannot be submitted.</p>';
      return;
    }
    const mrv = line?.mrv || zero, ets = line?.ets || zero, dcs = line?.dcs || 0;
    control('emCalc').innerHTML = `<table class="voyage-emission-grid">
        <thead><tr><th scope="col">GHG</th><th scope="col">MRV<span>[m tonnes]</span></th><th scope="col">ETS<span>[m tonnes]</span></th><th scope="col">DCS<span>[m tonnes]</span></th></tr></thead>
        <tbody>
          <tr><th scope="row">CH₄</th><td>${num(mrv.ch4, mrv.ch4 ? 3 : 2)}</td><td>${num(ets.ch4, ets.ch4 ? 3 : 2)}</td><td>—</td></tr>
          <tr><th scope="row">CO₂</th><td>${num(mrv.co2)}</td><td>${num(ets.co2)}</td><td>${num(dcs)}</td></tr>
          <tr><th scope="row">N₂O</th><td>${num(mrv.n2o, mrv.n2o ? 3 : 2)}</td><td>${num(ets.n2o, ets.n2o ? 3 : 2)}</td><td>—</td></tr>
        </tbody><tfoot><tr><th scope="row">Total CO₂eq<br>(GWP100)</th><td>${num(mrv.co2e)}</td><td>${num(ets.co2e)}</td><td>${num(dcs)}</td></tr></tfoot>
    </table>${line?.ruleVersions ? `<p class="voyage-emission-rule">Rule versions: ${esc(line.ruleVersions.mrv)} · ${esc(line.ruleVersions.ets)} · ${esc(line.ruleVersions.dcs)}</p>` : ''}`;
  }
  function refreshPreview(c) {
    clearTimeout(previewTimer);
    const key = previewKey(c);
    if (c.unknown && c.fuel && !c.invalidClass) { preview = null; previewFor = ''; drawPreview(null, true); return; }
    // yıllık kayıtta satır miktarı > 0; sefer / liman kaydında 0 (ölçülmüş sıfır) da geçerli
    const amountOk = annualMode ? c.mass > 0 : c.hasAmount && c.mass >= 0;
    if (!c.fuel || !amountOk || !c.category || c.invalidClass) { preview = null; previewFor = ''; drawPreview(null); return; }
    if (key === previewFor && preview) { drawPreview(preview); return; }
    previewTimer = setTimeout(async () => {
      const mine = ++previewSeq;
      try {
        const r = await api.computeEmissions([{ fuelKey: c.fuel, mass: c.mass, machine: c.mach, category: c.category, redII: false }], year, previewIce(), previewDate());
        if (mine !== previewSeq) return;
        preview = { ...r.lines[0], ruleVersions: r.ruleVersions }; previewFor = key;
        drawPreview(preview); save.disabled = !canSave(calculate());
      } catch (e) { if (mine === previewSeq) { preview = null; previewFor = ''; drawPreview(null); toast(e?.message || 'The emissions could not be calculated.'); } }
    }, 200);
  }
  const canSave = c => Boolean(c.fuel && c.category && !c.invalidClass && !(portMode && !activityValue())
    && (c.unknown || ((annualMode ? c.mass > 0 : c.hasAmount && c.mass >= 0) && preview && previewFor === previewKey(c))));
  function recompute() {
    const current = calculate();
    const { fuel, mass, category, invalidClass } = current;
    fuelFields.forEach(field => { field.disabled = !fuel; });
    if (annualPortActivity) annualPortActivity.parentElement.hidden = category !== 'Within port';
    densInput.parentElement.hidden = !byVolume() || current.unknown;
    control('emAmt').disabled = !fuel || current.unknown;
    unitInput.disabled = !fuel || current.unknown;
    if (criteriaMenu) {
      criteriaMenu.setAttribute('aria-disabled', String(!fuel));
      if (!fuel) criteriaMenu.open = false;
    }
    classInput.setCustomValidity(invalidClass ? i18n('Select an emission source class available for this fuel.') : '');
    save.disabled = !canSave(current);
    refreshPreview(current);
  }
  // Varsayılan yoğunluk yakıta göre gelir; kullanıcı değiştirdiyse korunur
  const defaultDensity = () => { const c = selectedFuel(); return FUEL_DENSITY[fuelInput.value] ?? FUEL_DENSITY[c?.fuelKey] ?? 0.9; };
  densInput.oninput = () => { densInput.dataset.touched = '1'; recompute(); };
  unitInput.onchange = () => { if (byVolume() && !densInput.value) densInput.value = defaultDensity(); recompute(); };
  fuelInput.onchange = () => {
    classList.innerHTML = options(allowedClasses().map(([label]) => label), null, true);
    if (!densInput.dataset.touched) densInput.value = selectedFuel() ? defaultDensity() : '';
    recompute();
  };
  classInput.oninput = recompute;
  classInput.onchange = recompute;
  control('emAmt').oninput = recompute;
  if (unknownInput) unknownInput.onchange = recompute;
  activities.forEach(input => { input.onchange = recompute; });
  if (annualActivity) annualActivity.onchange = recompute;
  if (criteriaMenu) {
    const summary = $('summary', criteriaMenu);
    summary.onclick = event => { if (!selectedFuel()?.fuelKey) event.preventDefault(); };
    criteriaMenu.onchange = () => { control('emCriteriaText').textContent = criteriaValue(); };
    criteriaMenu.onkeydown = event => {
      if (event.key !== 'Escape' || !criteriaMenu.open) return;
      event.stopPropagation();
      criteriaMenu.open = false;
      summary.focus();
    };
    m2.el.addEventListener('click', event => { if (!criteriaMenu.contains(event.target)) criteriaMenu.open = false; });
  }
  if (editing) {
    const entries = [...fuels];
    const sameFuel = ([, fuel]) => fuel.fuelKey === editing.fuelKey;
    fuelInput.value = (entries.find(entry => sameFuel(entry) && entry[1].label === editing.fuelLabel)
      || (fuels.has(editing.fuelKey) ? [editing.fuelKey] : entries.find(sameFuel)))?.[0] || '';
    annualActivity.value = editing.category;
    annualPortActivity.value = /^(at berth|movement)$/i.test(editing.activity)
      ? (editing.activity.toLowerCase() === 'at berth' ? 'At berth' : 'Movement') : '';
    control('emType').value = i18n(editing.sourceType || '');
    classInput.value = editing.sourceClass === 'Not applicable' ? '' : i18n(editing.sourceClass);
    control('emName').value = editing.sourceName || '';
    control('emAmt').value = editing.amount;
    control('emLcv').value = editing.lcv || '';
    control('emDiff').value = editing.diff || '';
  }
  fuelInput.onchange();
  fuelInput.focus();
  control('emClose').onclick = m2.close;
  save.onclick = () => {
    const current = calculate();
    const { fuel, mass, mach, category, fuelLabel, sourceClassLabel } = current;
    const portActivity = activityValue();
    if (!fuel || !category || (portMode && !portActivity)) return;
    if (!canSave(current)) return;   // sunucunun hesabı gelmeden kaydedilmez (miktar bilinmiyorsa hesap yok)
    const unknown = current.unknown;
    const em = unknown ? { co2: null, ch4: null, n2o: null, co2e: null } : preview.mrv, ets = unknown ? null : preview.ets.co2e;
    if (!classInput.reportValidity()) return;
    if (annualMode && !(mass > 0)) { toast(byVolume() ? 'Amount and density must be > 0' : 'Amount must be greater than 0.'); return; }
    const rep = (m2.el.querySelector('input[name="emRep"]:checked') || {}).value || 'Fuel Consumption';
    const annualPort = category === 'Within port' ? annualPortActivity?.value || 'Port call' : 'Voyage';
    const row = { report: rep, fuelKey: fuel, fuelLabel, sourceType: toOriginal(control('emType').value.trim(), srcTypes) || (annualMode ? '' : srcTypes[0]), sourceClass: mach, sourceClassLabel, sourceName: control('emName').value, amount: mass, unit: amountUnit,
      ...(byVolume() ? { volume: +control('emAmt').value, density: +densInput.value } : {}), category, activity: annualMode ? annualPort : category, portActivity, lcv: control('emLcv').value, diff: annualMode ? control('emDiff').value : criteriaValue(), ef: 'Default', co2: em.co2, ch4: em.ch4, n2o: em.n2o, co2e: em.co2e, mrv: em.co2e, ets, dcs: unknown ? null : preview.dcs };
    if (annualMode) {
      // gaz kırılımı sunucunun hesabından (MRV ve ETS ayrı)
      row.mrvGas = { co2: em.co2, ch4: em.ch4, n2o: em.n2o };
      row.etsGas = { co2: preview.ets.co2, ch4: preview.ets.ch4, n2o: preview.ets.n2o };
    }
    if (!annualMode) VF.emissions.push(row);
    m2.close(); onAdd(row);
  };
}

const ANNUAL_FORM_TABS = [
  ['period', 'Reporting period'], ['co2', 'CO₂eq Emissions'], ['totals', 'Totals'],
  ['distance', 'Distance, time and transport work'], ['efficiency', 'Energy efficiency'],
];

const ANNUAL_SCOPES = [
  ['EU–EU', 'From voyages between ports under a MS jurisdiction'],
  ['EU→non-EU', 'From voyages which departed from ports under a MS jurisdiction'],
  ['non-EU→EU', 'From voyages to ports under a MS jurisdiction'],
  ['Within port', 'Occurred within ports under a MS jurisdiction'],
];
const ANNUAL_GASES = [['ch4', 'CH₄'], ['co2', 'CO₂'], ['n2o', 'N₂O']];
const annualNumber = value => value == null ? '—' : num(value);
const annualInputNumber = value => value == null ? '' : Number(value.toFixed(9));

function annualActivityLabel(row) {
  if (row.category !== 'Within port') return 'Voyage';
  const labels = { 'at berth': 'At Berth', movement: 'Movement', 'at anchorage': 'At Anchorage' };
  const activity = labels[row.activity?.toLowerCase()];
  return activity ? `In Port - ${activity}` : 'In Port';
}

// Elle düzeltilen gaz miktarlarından CO₂e: kaydın hesaplandığı kural sürümünün GWP'siyle (sunucu kayda yazar; GWP'si yazılmamış
// eski kayıtlarda sunucu gibi AR5)
const LEGACY_GWP = { ch4: 28, n2o: 265 };
const annualGwp = (source, regime) => { const g = source?.[regime === 'ets' ? 'etsGwp' : 'mrvGwp']; return g ? { ch4: +g.ch4, n2o: +g.n2o } : LEGACY_GWP; };
function annualRegimeTotals(rows, regime, overrides = {}, gwp = LEGACY_GWP) {
  const scopes = [...ANNUAL_SCOPES];
  if (regime === 'mrv') {
    scopes.splice(3, 0, ['At berth', 'Occurred within ports under a MS jurisdiction at berth']);
    if (rows.some(row => row.category === 'Out of scope') || overrides['Out of scope']) {
      scopes.push(['Out of scope', 'From voyages outside the above categories']);
    }
  }
  const groups = scopes.map(([key, label]) => {
    const covered = key === 'At berth'
      ? rows.filter(row => row.category === 'Within port' && row.activity.toLowerCase() === 'at berth')
      : rows.filter(row => row.category === key);
    const changed = overrides[key] || {};
    const gas = Object.fromEntries(ANNUAL_GASES.map(([name]) => {
      const values = covered.map(row => row[`${regime}Gas`]?.[name]);
      return [name, changed[name] ?? (values.some(value => value == null) ? null : values.reduce((sum, value) => sum + value, 0))];
    }));
    const co2e = ANNUAL_GASES.some(([name]) => changed[name] != null)
      ? (Object.values(gas).every(value => value != null) ? gas.co2 + gas.ch4 * gwp.ch4 + gas.n2o * gwp.n2o : null)
      : covered.reduce((sum, row) => sum + row[regime], 0);
    return { key, label, ...gas, co2e };
  });
  // H59: "At berth" Within port'un içinde zaten var; "Out of scope" MRV/ETS kapsamında değil — ikisi de toplama girmez
  const fullGroups = groups.filter(group => group.key !== 'At berth' && group.key !== 'Out of scope');
  const total = Object.fromEntries(['ch4', 'co2', 'n2o', 'co2e'].map(key => [key,
    fullGroups.some(group => group[key] == null) ? null : fullGroups.reduce((sum, group) => sum + group[key], 0),
  ]));
  return { total, groups };
}

function annualTotals(rows, overrides = {}, source = null) {
  const sum = (key, list = rows) => list.reduce((total, row) => total + row[key], 0);
  // H59: kapsam dışı satırlar MRV ve ETS toplamına girmez (DCS küresel kapsamlıdır, tüm satırları sayar)
  const inScope = rows.filter(row => row.category !== 'Out of scope');
  const mrv = overrides.mrv ? annualRegimeTotals(rows, 'mrv', overrides.mrv, annualGwp(source, 'mrv')).total.co2e : sum('mrv', inScope);
  const ets = overrides.ets ? annualRegimeTotals(rows, 'ets', overrides.ets, annualGwp(source, 'ets')).total.co2e : sum('ets', inScope);
  return { cons: sum('amount'), mrv, ets, dcs: sum('dcs') };
}

function annualTotalsHtml(rows, regime, overrides, consumption, source = null) {
  const { total, groups } = annualRegimeTotals(rows, regime, overrides[regime], annualGwp(source, regime));
  const wrap = (label, html) => `<div class="annual-totals-table-wrap" role="region" aria-label="${label}" tabindex="0">${html}</div>`;
  const numeric = (key, field, label, value) => `<input type="number" min="0" step="any" aria-label="${esc(label)}"
    data-af-override="${esc(key)}" data-af-value="${field}" value="${annualInputNumber(value)}">`;
  const output = (key, field, value) => `<output data-af-output="${esc(key)}" data-af-value="${field}">${annualNumber(value)}</output>`;
  const gasHeaders = ANNUAL_GASES.map(([, label]) => `<th scope="col">${label}<span>[m tonnes]</span></th>`).join('');
  const fuel = wrap('Fuel consumption', `<table class="annual-totals-grid">
    <thead><tr><th scope="col">Fuel Consumption</th><th scope="col">m tonnes</th></tr></thead>
    <tbody><tr><th scope="row">Total</th><td>${num(consumption)}</td></tr></tbody></table>`);
  const exceptions = regime === 'ets' ? [
    'Assigned to small islands - ETS Article 12(3-d)',
    'Assigned to outermost regions - ETS Article 12(3-b)',
    'Assigned to transnational PSC / PSO - ETS Article 12(3-c)',
  ].map(label => `<tr><th scope="row">${label}</th><td>—</td><td>—</td><td>—</td><td>—</td></tr>`).join('') : '';
  const emissions = wrap('Emissions by activity', `<table class="annual-totals-grid">
    <thead><tr><th scope="col">Emissions</th>${gasHeaders}<th scope="col">CO₂eq<span>[m tonnes]</span></th></tr></thead>
    <tbody><tr><th scope="row">Total</th>${[...ANNUAL_GASES.map(([key]) => key), 'co2e'].map(key =>
      `<td>${output('total', key, total[key])}</td>`).join('')}</tr>
    ${groups.map(group => `<tr><th scope="row">${group.label}</th>${ANNUAL_GASES.map(([key, label]) =>
      `<td>${numeric(group.key, key, `${group.label} ${label}`, group[key])}</td>`).join('')}
      <td>${output(group.key, 'co2e', group.co2e)}</td></tr>`).join('')}${exceptions}</tbody></table>`);
  const ccs = regime === 'ets' ? wrap('CCS and CCU', `<table class="annual-totals-grid annual-ccs-grid">
    <thead><tr><th scope="col">CCS and CCU</th>
      <th scope="col">CO₂ emissions verified as captured and transported for permanent storage (Article 12.3a.)<span>[m tonnes]</span></th>
      <th scope="col">CO₂ emissions which are considered to have been captured and utilised (Article 12.3b.)<span>[m tonnes]</span></th>
      <th scope="col">CO₂eq<span>[m tonnes]</span></th></tr></thead>
    <tbody>${ANNUAL_SCOPES.map(([key, label]) => {
      const { storage = 0, utilisation = 0 } = overrides.ccs?.[key] || {};
      return `<tr><th scope="row">${label}</th>
        <td>${numeric(key, 'storage', `${label} CO₂ stored`, storage)}</td>
        <td>${numeric(key, 'utilisation', `${label} CO₂ utilised`, utilisation)}</td>
        <td>${output(key, 'ccs', storage + utilisation)}</td></tr>`;
    }).join('')}</tbody></table>`) : '';
  return `<div class="annual-totals"><div class="tabs annual-totals-tabs">${['mrv', 'ets'].map(key =>
    `<button type="button" data-af-regime="${key}"${key === regime ? ' class="active" aria-current="true"' : ''}>${key.toUpperCase()}</button>`).join('')}</div>
    ${fuel}${emissions}${ccs}</div>`;
}

function annualMeasurements(measured, source, ice) {
  const total = (regular, throughIce, fallback) => regular == null
    ? fallback ?? (ice ? throughIce : undefined)
    : regular + (ice ? throughIce ?? 0 : 0);
  return {
    distance: total(measured.regularDistanceNm, measured.iceDistanceNm, source?.distanceNm),
    hours: total(measured.regularSeaHours, measured.iceSeaHours, source?.seaHours),
  };
}

function annualDistanceHtml(measured, totals, ice) {
  const row = (key, label, unit, { indented = false, throughIce = false } = {}) => {
    const id = `af-${key}`;
    const help = key === 'regularSeaHours'
      ? '<span class="port-call-total-help" role="img" aria-label="Hours of regular navigation at sea" title="Hours of regular navigation at sea">?</span>' : '';
    return `<div class="annual-distance-row${indented ? ' annual-distance-subrow' : ''}">
      <div class="annual-distance-label"><label for="${id}">${label}</label>${help}</div><input type="number" min="0" step="any" id="${id}" data-af-measure="${key}"
        value="${throughIce && !ice ? 0 : annualInputNumber(measured[key])}"${throughIce && !ice ? ' disabled' : ''}>
      <span>${unit}</span></div>`;
  };
  const sum = (key, label, unit) => `<div class="annual-distance-row annual-distance-total">
    <span>${label}</span><output data-af-measure-total="${key}">${annualNumber(totals[key])}</output><span>${unit}</span></div>`;
  return `<div class="annual-distance-fields">
    ${sum('distance', 'Total distance travelled', 'n miles')}
    ${row('regularDistanceNm', 'Regular navigation', 'n miles', { indented: true })}
    ${row('iceDistanceNm', 'Through ice', 'n miles', { indented: true, throughIce: true })}
    ${sum('hours', 'Time spent at sea', 'hours')}
    ${row('regularSeaHours', 'Regular navigation', 'hours', { indented: true })}
    ${row('iceSeaHours', 'Through ice', 'hours', { indented: true, throughIce: true })}
    ${row('anchorageHours', 'Time at anchorage', 'hours')}
    ${row('transportWorkMass', 'Total transport work (mass)', 'm tonnes · n miles')}
  </div>`;
}

const ANNUAL_LIST_COLUMNS = [
  { key: 'period', label: 'Reporting period', value: row => `${row.period} ${row.dateRange}` },
  { key: 'filling', label: 'Data filling' },
  { key: 'distance', label: 'Distance travelled', unit: 'n miles' },
  { key: 'hours', label: 'Time at sea', unit: 'hours' },
  { key: 'co2e', label: 'CO₂eq emissions', unit: 'm tonnes' },
  { key: 'status', label: 'Emission report status', value: row => ER_DETAIL_STATUS[row.status] || row.status },
  { key: 'company', label: 'Company' },
];

async function renderAnnualEmissions(imo, box, company) {
  const statusHelp = 'Status of the MRV emission report for this ship and reporting period.';
  box.innerHTML = `<section class="annual-emissions">
    <div class="annual-emissions-empty" role="status" data-annual-notice></div>
    <form class="annual-emissions-filter hidden">
      <div class="annual-emissions-filter-fields">
        <div class="annual-emissions-field"><label for="annualFilterPeriod">Reporting Period</label><select id="annualFilterPeriod" name="period"></select></div>
        <div class="annual-emissions-field"><label for="annualFilterStatus">Emission report status</label><select id="annualFilterStatus" name="status">
          <option value=""></option>${Object.entries(ER_DETAIL_STATUS).map(([value, label]) => `<option value="${value}">${esc(label)}</option>`).join('')}
        </select></div>
      </div>
      <div class="annual-emissions-filter-actions"><button class="btn">Search</button><button type="reset" class="btn">Reset</button></div>
    </form>
    <div class="annual-emissions-results hidden">
      <div class="annual-emissions-table" tabindex="0" role="region" aria-label="Annual emissions records"><table class="annual-emissions-grid">
        <thead><tr><th scope="col" aria-label="Actions"></th>${ANNUAL_LIST_COLUMNS.map(column => {
          if (column.key === 'period') return '<th scope="col" aria-sort="ascending"><button type="button" class="annual-emissions-sort">Reporting period ↑</button></th>';
          const help = column.key === 'status' ? ` <span class="annual-emissions-report-help" role="img" aria-label="${statusHelp}" title="${statusHelp}">?</span>` : '';
          return `<th scope="col">${column.label}${help}${column.unit ? `<small>[${column.unit}]</small>` : ''}</th>`;
        }).join('')}</tr></thead><tbody></tbody>
      </table></div>
      <div class="annual-emissions-pager">
        <div class="annual-emissions-page-controls"></div>
        <div class="annual-emissions-export"><button type="button" data-export="pdf">PDF</button>
          <button type="button" data-export="xls">XLS</button><button type="button" data-export="csv">CSV</button></div>
        <span class="annual-emissions-count" aria-live="polite"></span>
      </div>
    </div>
    <div class="annual-emissions-actions"><button class="btn" id="addAnnualEmission">Add Annual emission</button></div>
  </section>`;
  const notice = $('[data-annual-notice]', box);
  const form = $('.annual-emissions-filter', box);
  const periodFilter = $('#annualFilterPeriod', form);
  const results = $('.annual-emissions-results', box);
  const body = $('tbody', results);
  const pager = $('.annual-emissions-page-controls', results);
  const sort = $('.annual-emissions-sort', results);
  const add = $('#addAnnualEmission', box);
  const pageSize = 25;
  let filters = {}, page = 1, pages = 1, direction = 1, filtered = [];
  let records, availablePeriods, loadError, foreign = [];
  const open = period => openAnnualEmissions(imo, records, availablePeriods, period, item => {
    records.set(item.period, item);
    if (!box.isConnected) return;
    resetFilters();
    draw(item.period);
  });
  const dayMonth = date => fmtDMY(date).slice(0, 5).replace('-', '/');
  const measureText = value => value == null ? '—' : value.toLocaleString('en-US', { useGrouping: false, maximumFractionDigits: 2 });

  function rowsHtml(rows) {
    return rows.map(row => `<tr${row.readOnly ? ' class="annual-foreign" title="Recorded by the previous company (read-only)"' : ''}><td><button type="button" class="btn split"${row.readOnly ? ' disabled' : ` data-annual-period="${row.period}"`}>Actions<i></i></button></td>
      <td><div class="annual-emissions-period">${row.period}<small>${esc(row.dateRange)}</small></div></td>
      <td>${row.filling}</td><td>${measureText(row.distance)}</td><td>${measureText(row.hours)}</td>
      <td>${annualNumber(row.co2e)}</td><td>${esc(ER_DETAIL_STATUS[row.status] || row.status)}</td><td>${esc(row.company || '—')}</td></tr>`).join('');
  }

  function showNotice(message, role = 'status') {
    notice.classList.toggle('hidden', !message);
    notice.textContent = message;
    notice.setAttribute('role', role);
    form.classList.toggle('hidden', Boolean(message));
    results.classList.toggle('hidden', Boolean(message));
  }

  function draw(savedPeriod) {
    if (!records.size && !foreign.length) { showNotice('No Annual emissions have been added'); return; }
    showNotice('');
    const periods = [...new Set([...records.keys(), ...foreign.map(item => item.period)])].sort((a, b) => a - b);
    periodFilter.innerHTML = options(periods, periodFilter.value);
    // Önceki şirketin (kısmi dönem) kayıtları da listelenir, salt-okunur (THETIS)
    filtered = [...records.values(), ...foreign]
      .filter(item => (!filters.period || String(item.period) === filters.period) &&
        (!filters.status || item.emissionReportStatus === filters.status))
      .sort((a, b) => direction * (a.period - b.period) || String(a.fromDate).localeCompare(String(b.fromDate)))
      .map(item => {
        const { distance, hours } = annualMeasurements(item.measurements || {}, item, item.discriminateIce);
        return { period: item.period, dateRange: `(${dayMonth(item.fromDate)} - ${dayMonth(item.toDate)})`,
          filling: (item.automaticFill ?? Boolean(item.sourceIds?.length)) ? 'Automatic' : 'Manual', distance, hours,
          co2e: annualTotals(item.rows, item.totalsOverrides || {}, item).mrv, status: item.emissionReportStatus || '',
          company: item.company || company, readOnly: Boolean(item.readOnly) };
      });
    pages = Math.max(1, Math.ceil(filtered.length / pageSize));
    const savedIndex = filtered.findIndex(row => row.period === savedPeriod);
    if (savedIndex >= 0) page = Math.floor(savedIndex / pageSize) + 1;
    page = Math.max(1, Math.min(page, pages));
    const start = (page - 1) * pageSize;
    const visible = filtered.slice(start, start + pageSize);
    body.innerHTML = visible.length ? rowsHtml(visible) : '<tr><td colspan="8">No matching annual emissions.</td></tr>';
    pager.innerHTML = pagerHtml(page, pages, !filtered.length);
    $('#pgInput', pager).setAttribute('aria-label', 'Page');
    for (const [action, label] of Object.entries({ first: 'First page', prev: 'Previous page', next: 'Next page', last: 'Last page', refresh: 'Refresh' })) {
      $(`[data-pg="${action}"]`, pager).setAttribute('aria-label', label);
    }
    $('.annual-emissions-count', results).textContent = visible.length
      ? `Displaying ${start + 1} - ${start + visible.length} of ${filtered.length}` : 'Displaying 0 of 0';
    sort.textContent = `Reporting period ${direction === 1 ? '↑' : '↓'}`;
    sort.closest('th').setAttribute('aria-sort', direction === 1 ? 'ascending' : 'descending');
    results.querySelectorAll('[data-export]').forEach(button => { button.disabled = !filtered.length; });
    if (savedIndex >= 0) body.rows[savedIndex - start]?.scrollIntoView({ block: 'nearest' });
  }

  function resetFilters() {
    periodFilter.value = '';
    $('#annualFilterStatus', form).value = '';
    filters = {};
    page = 1;
  }

  async function load() {
    add.disabled = true;
    showNotice('Loading annual emissions…');
    try {
      const result = await api.shipAnnualEmissions(imo);
      records = new Map(result.items.filter(item => !item.readOnly).map(item => [item.period, item]));
      foreign = result.items.filter(item => item.readOnly);
      availablePeriods = result.availablePeriods || [];
      loadError = undefined;
      draw();
      return true;
    } catch (error) {
      records = undefined;
      loadError = error;
      const message = error.status === 401
        ? 'Your session has expired. Select Add Annual emission to sign in again.'
        : 'Could not load annual emissions. Select Add Annual emission to try again.';
      showNotice(message, 'alert');
      return false;
    } finally {
      add.disabled = false;
    }
  }

  form.onsubmit = event => {
    event.preventDefault();
    filters = Object.fromEntries(new FormData(form));
    page = 1;
    draw();
  };
  form.onreset = event => {
    event.preventDefault();
    resetFilters();
    draw();
  };
  sort.onclick = () => { direction = -direction; page = 1; draw(); };
  body.onclick = event => {
    const button = event.target.closest('[data-annual-period]');
    if (!button) return;
    event.stopPropagation();
    const period = Number(button.dataset.annualPeriod);
    const item = records.get(period);
    const linked = Boolean(item.emissionReportStatus);
    const canWrite = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
    popup(button, `<div class="item" data-go="edit">Edit</div>
      ${canWrite ? (linked ? '<div class="item disabled" aria-disabled="true" title="This annual record has a linked emission report.">Delete</div>' : '<div class="item" data-go="delete">Delete</div>') : ''}
      ${linked || canWrite ? `<div class="item">Emission Report <span>›</span><div class="menu sub">
        <div class="item" data-go="${linked ? 'view-report' : 'create-report'}">${linked ? 'View' : 'Create'}</div></div></div>` : ''}`, async action => {
      if (action === 'edit') { open(period); return; }
      if (action === 'create-report') { openEmissionReportParticulars(imo, period, [...records.keys()]); return; }
      if (action === 'view-report') {
        try {
          const report = await findShipMrvReport(imo, period);
          if (!box.isConnected) return;
          if (report) showShipEmissionReport(report.id);
          else toast('The emission report could not be found.');
        } catch (error) { toast(error.message || 'Could not open the emission report.'); }
        return;
      }
      if (!item.id || !confirm(`Delete annual emissions for reporting period ${period}?`)) return;
      button.disabled = true;
      try {
        await api.deleteAnnualEmissions(imo, item.id);
        records.delete(period);
        if (box.isConnected) { resetFilters(); draw(); }
      } catch (error) {
        toast(error.message || 'Could not delete annual emissions.');
      } finally { button.disabled = false; }
    });
  };
  pager.onclick = event => {
    const action = event.target.dataset.pg;
    if (action === 'refresh') load();
    else if (action) { page = { first: 1, prev: page - 1, next: page + 1, last: pages }[action]; draw(); }
  };
  pager.onchange = event => {
    page = Math.trunc(Number(event.target.value) || 1);
    draw();
  };
  $('.annual-emissions-export', results).onclick = event => {
    const type = event.target.dataset.export;
    const columns = ANNUAL_LIST_COLUMNS.map(column => ({ ...column, label: column.unit ? `${column.label} [${column.unit}]` : column.label }));
    if (type === 'csv') exportCsv(columns, filtered, `${imo}-annual-emissions.csv`);
    if (type === 'xls') exportXls(columns, filtered, `${imo}-annual-emissions.xls`);
    if (type === 'pdf') exportPdf(columns, filtered, `${imo}-annual-emissions.pdf`, `Annual emissions — IMO ${imo}`);
  };
  add.onclick = async () => {
    if (loadError?.status === 401) { openLogin(); return; }
    if (!records && !(await load())) return;
    if (box.isConnected) open('');
  };
  await load();
}

function openShipEmissionReportMenu(anchor, imo) {
  const canCreate = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  const sh = SHIPS.find(x => x._imo === imo || x.imo === imo);
  const ers = sh?._ers || [], feus = sh?._feus || [];
  // H29: "View reports" menüde olmayan Türkçe iç sayfaya (#private/ereports) gitmez; raporlar doğrudan listelenir
  const create = (go, list) => canCreate && fleetHasScope(sh || {}, go === 'create-feu' ? 'FuelEu' : 'MrvEts')
    ? `<div class="item" data-go="${go}">Create new</div>` : list.length ? '' : '<div class="item disabled" aria-disabled="true">No reports</div>';
  popup(anchor, `<div class="item">MRV <span>›</span><div class="menu sub">
    ${create('create-report', ers)}
    ${ers.map(r => `<div class="item" data-go="er:${esc(r.id)}">Edit ${esc(r.period)}</div>`).join('')}
    </div></div><div class="item">FEU <span>›</span><div class="menu sub">
    ${create('create-feu', feus)}
    ${feus.map(r => `<div class="item" data-go="er:${esc(r.id)}">Edit ${esc(r.period)}</div>`).join('')}
    </div></div>`, action => {
    if (action === 'create-report') openEmissionReportParticulars(imo);
    else if (action === 'create-feu') openFeuReportParticulars(imo);
    else if (action.startsWith('er:')) showShipEmissionReport(action.slice(3));
  });
}

function showShipEmissionReport(id) {
  location.hash = erDetailPath(id);
}

async function findShipMrvReport(imo, period) {
  const { reports } = await api.emissionReports();
  return reports.find(report => report.imo === imo && report.period === period && report.regime === 'Mrv');
}

async function openEmissionReportParticulars(imo, initialPeriod, knownPeriods) {
  const creationDate = new Intl.DateTimeFormat('en-GB', { dateStyle: 'short', timeStyle: 'short', hour12: false })
    .format(new Date()).replaceAll('/', '-').replace(',', '');
  const reporter = CURRENT_ME?.fullName || CURRENT_ME?.userName || '—';
  const help = 'Choose the reporting period of the annual emission record.';
  const form = modal('Emission report particulars', `<dl class="er-particulars-fields">
    <div><dt>Creation date</dt><dd>${esc(creationDate)}</dd></div>
    <div><dt>Reporter</dt><dd>${esc(reporter)}</dd></div>
    <div><dt><label for="erParticularsPeriod">Reporting period *</label>
      <span class="port-call-total-help" role="img" aria-label="${help}" title="${help}">?</span></dt>
      <dd><select id="erParticularsPeriod" required disabled></select></dd></div>
    </dl><p class="er-create-error" id="erParticularsMessage" role="status" hidden></p>`,
    '<button type="button" class="btn" id="erParticularsSave" disabled>Save</button><button type="button" class="btn" id="erParticularsClose">Close</button>',
    { className: 'er-create-dialog' });
  const select = $('#erParticularsPeriod', form.el);
  const save = $('#erParticularsSave', form.el);
  const message = $('#erParticularsMessage', form.el);
  const showMessage = (text, role = 'status') => {
    message.textContent = text;
    message.setAttribute('role', role);
    message.hidden = !text;
  };
  $('#erParticularsClose', form.el).onclick = form.close;
  select.onchange = () => { save.disabled = !select.value; };
  save.onclick = () => confirmEmissionReportPeriod(form, imo, Number(select.value));

  try {
    // THETIS: liste yalnız mevcut yıllık emisyon (Annual emissions) kayıtlarının dönemlerini içerir
    if (!knownPeriods) showMessage('Loading reporting periods…');
    const periods = knownPeriods ?? (await api.shipAnnualEmissions(imo)).items.map(item => item.period);
    if (!form.el.isConnected) return;
    if (!periods.length) { showMessage('No annual emissions record found. First add an annual emission in Ship > Edit > Annual emissions.'); return; }
    select.innerHTML = options([...new Set(periods)].sort((a, b) => a - b), initialPeriod);
    select.disabled = false;
    save.disabled = !select.value;
    showMessage('');
    select.focus();
  } catch (error) {
    showMessage(error.message || 'Could not load reporting periods.', 'alert');
  }
}

async function confirmEmissionReportPeriod(form, imo, period) {
  if (!period) return;
  // THETIS uyarı sırası: (yıl bitmediyse) "not yet over" → (kısmi kayıtsa) "DoC kısmi rapora verilmez" → oluştur.
  // İkisi de yoksa: "Reporting period cannot be changed" onayı.
  let partial = false;
  try {
    const rec = (await api.shipAnnualEmissions(imo)).items.find(item => item.period === period);
    partial = Boolean(rec && (rec.partial ?? ((rec.fromDate && !String(rec.fromDate).includes('-01-01')) ||
      (rec.toDate && !String(rec.toDate).includes('-12-31')))));
  } catch (e) { /* kayıt okunamazsa tam dönem varsay */ }
  if (!form.el.isConnected) return;
  const steps = [];
  if (period >= new Date().getFullYear()) steps.push(`<p>Reporting period ${period} is not yet over.</p>
    <p>Do you confirm creating the Emission Report before the end of the year?</p>`);
  if (partial) steps.push(`<p>Document of Compliance is not foreseen for partial emission reports.</p>
    <p>The Document of Compliance is issued only on the basis of the full emission report. Do you confirm creating the partial Emission Report?</p>`);
  if (!partial) steps.push(`<p>Once selected, Reporting period cannot be changed.</p>
    <p>Please confirm that this Emission Report refers to the Reporting period ${period}.</p>`);
  let step = 0;
  const warning = modal('Emission report Reporting period warning message', `<div class="annual-fill-message">
    <span class="annual-fill-icon" aria-hidden="true">!</span>
    <div id="erPeriodText">${steps[0]}</div>
    <p class="er-create-error" id="erPeriodError" role="alert" hidden></p></div>`,
    '<button type="button" class="btn" id="erPeriodConfirm">Confirm</button><button type="button" class="btn" id="erPeriodCancel">Close</button>',
    { stacked: true, className: 'annual-fill-dialog' });
  const parent = form.el.firstElementChild;
  const confirmButton = $('#erPeriodConfirm', warning.el);
  const closeButton = $('#erPeriodCancel', warning.el);
  const closeIcon = $('.modal-x', warning.el);
  const message = $('#erPeriodError', warning.el);
  const close = warning.close;
  warning.close = () => {
    if (confirmButton.disabled) return;
    close();
    parent.inert = false;
    $('#erParticularsSave', form.el).focus();
  };
  closeButton.onclick = closeIcon.onclick = warning.close;
  warning.el.addEventListener('click', event => {
    if (event.target !== warning.el) return;
    event.stopImmediatePropagation();
    warning.close();
  }, true);
  parent.inert = true;
  confirmButton.focus();

  confirmButton.onclick = async () => {
    if (step < steps.length - 1) { $('#erPeriodText', warning.el).innerHTML = steps[++step]; confirmButton.focus(); return; }
    confirmButton.disabled = closeButton.disabled = closeIcon.disabled = true;
    message.hidden = true;
    try {
      let report;
      try { report = await api.createReport(imo, 'Mrv', period, true); }
      catch (error) {
        if (error.status !== 409) throw error;
        report = await findShipMrvReport(imo, period);
        if (!report) throw error;
      }
      if (!form.el.isConnected) return;
      form.close();
      showShipEmissionReport(report.id);
    } catch (error) {
      message.textContent = error.message || 'Could not create the emission report.';
      message.hidden = false;
    } finally {
      confirmButton.disabled = closeButton.disabled = closeIcon.disabled = false;
    }
  };
}

// THETIS "FuelEU Report particulars": dönem (2025'ten itibaren, raporu olmayan yıllar) + kısmi raporlama From/To
function openFeuReportParticulars(imo) {
  const now = new Date(), p2 = n => String(n).padStart(2, '0');
  const creationDate = `${p2(now.getDate())}-${p2(now.getMonth() + 1)}-${now.getFullYear()} ${p2(now.getHours())}:${p2(now.getMinutes())}`;
  const reporter = CURRENT_ME?.fullName || CURRENT_ME?.userName || '—';
  const taken = new Set((SHIPS.find(x => x._imo === imo || x.imo === imo)?._feus || []).map(r => +r.period));
  const periods = Array.from({ length: Math.max(0, now.getFullYear() - 2025 + 1) }, (_, i) => 2025 + i).filter(y => !taken.has(y));
  const form = modal('FuelEU Report particulars', `<dl class="er-particulars-fields feu-particulars">
    <div><dt>Creation date</dt><dd>${esc(creationDate)}</dd></div>
    <div><dt>Reporter</dt><dd>${esc(reporter)}</dd></div>
    <div><dt><label for="feuPeriod">Reporting period *</label></dt>
      <dd><select id="feuPeriod" required><option value=""></option>${periods.map(y => `<option value="${y}">${y}</option>`).join('')}</select></dd></div>
    <div class="feu-partial"><label><input type="checkbox" id="feuPartial"> Partial reporting not covering the full Reporting Period</label></div>
    <div><dt><label for="feuFrom">From *</label></dt><dd><input type="date" id="feuFrom" disabled></dd></div>
    <div><dt><label for="feuTo">To *</label></dt><dd><input type="date" id="feuTo" disabled></dd></div>
    </dl><p class="er-create-error" id="feuMessage" role="alert" hidden></p>`,
    '<button type="button" class="btn" id="feuSave">Save</button><button type="button" class="btn" id="feuClose">Close</button>',
    { className: 'er-create-dialog' });
  const q = sel => $(sel, form.el);
  const select = q('#feuPeriod'), partial = q('#feuPartial'), from = q('#feuFrom'), to = q('#feuTo'), msg = q('#feuMessage');
  const showMsg = text => { msg.textContent = text; msg.hidden = !text; };
  // dönem seçilince From/To dönemin ilk/son günü (kısmi değilse pasif)
  const fill = () => {
    const y = select.value;
    from.value = y ? `${y}-01-01` : ''; to.value = y ? `${y}-12-31` : '';
    from.min = to.min = y ? `${y}-01-01` : ''; from.max = to.max = y ? `${y}-12-31` : '';
  };
  select.onchange = () => { fill(); showMsg(''); };
  partial.onchange = () => { from.disabled = to.disabled = !partial.checked; if (!partial.checked) fill(); };
  q('#feuClose').onclick = form.close;
  q('#feuSave').onclick = () => {
    const y = +select.value;
    if (!y) { showMsg('Reporting period is required.'); return; }
    if (partial.checked) {
      if (!from.value || !to.value) { showMsg('From and To are required.'); return; }
      if (!from.value.startsWith(`${y}-`) || !to.value.startsWith(`${y}-`) || from.value > to.value) {
        showMsg('From and To must be within the reporting period and From must not be after To.'); return;
      }
    }
    showMsg('');
    confirmFeuReportPeriod(form, imo, y, partial.checked ? from.value : `${y}-01-01`, partial.checked ? to.value : `${y}-12-31`);
  };
  select.focus();
}

// "FEU Report Reporting period warning message" → Confirm → rapor oluşturulur ve açılır
function confirmFeuReportPeriod(form, imo, period, fromIso, toIso) {
  const dm = iso => `${+iso.slice(8, 10)}/${+iso.slice(5, 7)}`;
  const warning = modal('FEU Report Reporting period warning message', `<div class="annual-fill-message">
    <span class="annual-fill-icon" aria-hidden="true">!</span>
    <div><p>Once selected, Reporting period cannot be changed.</p>
    <p>Please confirm that this FuelEU Report refers to the Reporting period ${period} (from ${dm(fromIso)} to ${dm(toIso)})</p></div>
    <p class="er-create-error" id="feuPeriodError" role="alert" hidden></p></div>`,
    '<button type="button" class="btn" id="feuPeriodConfirm">Confirm</button><button type="button" class="btn" id="feuPeriodCancel">Close</button>',
    { stacked: true, className: 'annual-fill-dialog' });
  const parent = form.el.firstElementChild;
  const confirmButton = $('#feuPeriodConfirm', warning.el), closeButton = $('#feuPeriodCancel', warning.el);
  const message = $('#feuPeriodError', warning.el);
  const close = warning.close;
  warning.close = () => { if (confirmButton.disabled) return; close(); parent.inert = false; $('#feuSave', form.el)?.focus(); };
  closeButton.onclick = $('.modal-x', warning.el).onclick = warning.close;
  parent.inert = true;
  confirmButton.focus();
  confirmButton.onclick = async () => {
    confirmButton.disabled = closeButton.disabled = true;
    message.hidden = true;
    const full = fromIso === `${period}-01-01` && toIso === `${period}-12-31`;
    try {
      const report = await api.createReport(imo, 'FuelEu', period, false, full ? undefined : fromIso, full ? undefined : toIso);
      close(); form.close();
      await reloadFleet();
      showShipEmissionReport(report.id);
    } catch (error) {
      message.textContent = error.message || 'Could not create the FuelEU report.';
      message.hidden = false;
    } finally {
      confirmButton.disabled = closeButton.disabled = false;
    }
  };
}

function openAnnualEmissions(imo, records, availablePeriods, initialPeriod, onSave) {
  const yearCount = new Date().getFullYear() - 2016 + 1;
  const years = [...new Set([
    ...Array.from({ length: yearCount }, (_, index) => 2016 + index), ...availablePeriods, ...records.keys(),
  ])].sort((a, b) => a - b);
  const annual = { tab: 'period', regime: 'mrv', saving: false };
  const firstDay = () => annual.period ? `${annual.period}-01-01` : '';
  const lastDay = () => annual.period ? `${annual.period}-12-31` : '';
  function selectPeriod(period) {
    const saved = records.get(period);
    annual.period = period;
    annual.tab = 'period';
    annual.regime = 'mrv';
    annual.fromDate = saved?.fromDate || firstDay();
    annual.toDate = saved?.toDate || lastDay();
    annual.partial = saved?.partial ?? false;
    annual.discriminateIce = saved?.discriminateIce ?? false;
    annual.recordedAt = saved?.recordedAt;
    annual.source = saved;
    annual.manual = saved?.rows.filter(row => row.manual) || [];
    annual.excluded = new Set(saved?.excludedSourceKeys || []);
    annual.measurements = { ...saved?.measurements };
    annual.overrides = structuredClone(saved?.totalsOverrides || {});
    loadPeriodGwp();
  }
  // Elle düzeltilen toplamların CO₂e'si: kayıt / önizleme kendi kural sürümünün GWP'sini taşır (GWP'si yazılmamış eski kayıtta sunucu gibi
  // AR5); henüz kaydı ve önizlemesi olmayan dönemde dönemin sonunda yürürlükteki MRV ve ETS sürümlerinin GWP'si sunucudan
  function gwpSource() { return annual.source || annual.periodGwp; }
  async function loadPeriodGwp() {
    annual.periodGwp = null;
    const period = annual.period;
    if (!period || annual.source) return;
    try {
      const at = lastDay();
      const [mrv, ets] = await Promise.all([api.ruleProfileInForce('Mrv', at), api.ruleProfileInForce('Ets', at)]);
      if (annual.period !== period || annual.source) return;
      annual.periodGwp = { mrvGwp: { ch4: mrv.gwpCh4, n2o: mrv.gwpN2o }, etsGwp: { ch4: ets.gwpCh4, n2o: ets.gwpN2o } };
      if (dialog.el.isConnected) render();
    } catch (e) { /* kural sürümü yoksa sunucu kayıtta açık hata verir */ }
  }
  selectPeriod(initialPeriod);

  const dialog = modal('Annual emissions', '<div id="afBody"></div><p id="afError" class="port-call-error" role="alert" hidden></p>',
    `<button class="btn" id="afSave">Save</button><button class="btn" id="afAuto">Automatic data filling</button>
     <button class="btn" id="afClose">Close</button>`, { className: 'voyage-dialog' });
  dialog.el.firstElementChild.classList.add('annual-emissions-dialog');
  const control = id => $(`#${id}`, dialog.el);
  const save = control('afSave');
  const auto = control('afAuto');
  const bounds = () => ({ period: annual.period, fromDate: annual.fromDate, toDate: annual.toDate });
  const matchingSource = () => annual.source?.fromDate === annual.fromDate && annual.source?.toDate === annual.toDate ? annual.source : undefined;
  const automaticRows = () => (matchingSource()?.rows || []).filter(row => !row.manual && !annual.excluded.has(row.sourceKey));
  const currentRows = () => [...automaticRows(), ...annual.manual];
  const currentTotals = () => annualTotals(currentRows(), annual.overrides, gwpSource());
  const validRange = () => Boolean(annual.period && annual.fromDate && annual.toDate &&
    annual.fromDate >= firstDay() && annual.fromDate <= annual.toDate && annual.toDate <= lastDay());
  function showError(message = '') {
    const error = control('afError');
    error.textContent = message;
    error.hidden = !message;
  }
  function refreshButtons() {
    auto.disabled = annual.saving || !validRange();
    save.disabled = auto.disabled || Boolean($('[type="number"]:invalid', dialog.el));
  }

  function reportingHtml() {
    const date = (id, label, value) => `<div class="voyage-form-field"><label for="${id}">${label} *</label>
      <input id="${id}" type="date" value="${value}" min="${firstDay()}" max="${lastDay()}"${annual.partial ? '' : ' disabled'}></div>`;
    return `<div class="annual-period">
      <div class="annual-period-fields">
        <div class="voyage-form-field"><label for="afPeriod">Reporting period *</label>
          <select id="afPeriod">${options(years, annual.period)}</select></div>
        ${date('afFrom', 'From', annual.fromDate)}${date('afTo', 'To', annual.toDate)}
      </div>
      <div class="annual-period-options">
        <label><input id="afPartial" type="checkbox"${annual.partial ? ' checked' : ''}${annual.period ? '' : ' disabled'}> Partial reporting not covering the full Reporting Period</label>
        <label><input id="afIce" type="checkbox"${annual.discriminateIce ? ' checked' : ''}${annual.period ? '' : ' disabled'}> Discriminate navigation through ice</label>
      </div>
      <dl class="voyage-form-meta">
        <div><dt>Date of record</dt><dd>${esc(fmtDMY(annual.recordedAt) || '—')}</dd></div>
        <div><dt>Reporter</dt><dd>${esc(CURRENT_ME?.fullName || CURRENT_ME?.userName || '—')}</dd></div>
        <div><dt>Company</dt><dd>${esc(CURRENT_ME?.organizationName || '—')}</dd></div>
      </dl>
    </div>`;
  }

  function render() {
    const source = matchingSource();
    const sourceRows = automaticRows();
    const rows = [...sourceRows, ...annual.manual];
    const totals = annualTotals(rows, annual.overrides, gwpSource());
    const measured = annualMeasurements(annual.measurements, source, annual.discriminateIce);
    const fields = items => `<dl class="annual-data-fields">${items.map(([label, value, unit]) =>
      `<div><dt>${label}</dt><dd>${value == null ? '—' : `${num(value)} ${unit}`}</dd></div>`).join('')}</dl>`;

    let panel;
    switch (annual.tab) {
      case 'co2': panel = emissionsDraftHtml(rows, totals, 'annual'); break;
      case 'totals': panel = annualTotalsHtml(rows, annual.regime, annual.overrides, totals.cons, gwpSource()); break;
      case 'distance': panel = annualDistanceHtml(annual.measurements, measured, annual.discriminateIce); break;
      case 'efficiency': panel = fields([
        ['Fuel consumption per nautical mile', measured.distance > 0 ? totals.cons / measured.distance : null, 't/n mile'],
        ['CO₂ emissions per nautical mile', measured.distance > 0 ? totals.dcs / measured.distance : null, 't/n mile'],
      ]); break;
      default: panel = reportingHtml();
    }
    const tabs = (annual.period ? ANNUAL_FORM_TABS : ANNUAL_FORM_TABS.slice(0, 1)).map(([key, label]) =>
      `<button type="button" data-af-tab="${key}"${key === annual.tab ? ' class="active" aria-current="true"' : ''}>${label}</button>`).join('');
    control('afBody').innerHTML = `
      <div class="voyage-total"><span>Total CO₂eq Emissions</span>
        <span class="voyage-total-value">${annual.period ? annualEmissionSummary(totals) : '0.00 m tonnes'}</span></div>
      <div class="tabs mp-tabs" id="afTabs">${tabs}</div>
      <div class="voyage-tab-panel">${panel}</div>`;
    control('afTabs').onclick = event => {
      const button = event.target.closest('[data-af-tab]');
      if (!button || annual.saving) return;
      annual.tab = button.dataset.afTab;
      render();
      $(`[data-af-tab="${annual.tab}"]`, dialog.el).focus();
    };

    if (annual.tab === 'period') {
      control('afPeriod').onchange = event => {
        selectPeriod(Number(event.target.value) || '');
        showError();
        render();
        control('afPeriod').focus();
      };
      control('afPartial').onchange = event => {
        annual.partial = event.target.checked;
        if (!annual.partial) {
          annual.fromDate = firstDay();
          annual.toDate = lastDay();
        }
        showError();
        render();
        control('afPartial').focus();
      };
      control('afIce').onchange = event => { annual.discriminateIce = event.target.checked; };
      [['afFrom', 'fromDate'], ['afTo', 'toDate']].forEach(([id, key]) => {
        control(id).oninput = event => {
          annual[key] = event.target.value;
          $('.voyage-total-value', dialog.el).textContent = annualEmissionSummary(currentTotals());
          showError(validRange() ? '' : 'Enter dates in the selected reporting year, with From on or before To.');
          refreshButtons();
        };
      });
    }
    if (annual.tab === 'co2') {
      control('vfAddEm').onclick = () => openAddEmission(null, annual.period, row => {
        annual.manual.push({ ...row, manual: true });
        render();
      }, false, true);
      dialog.el.querySelectorAll('[data-em-actions]').forEach(button => {
        button.onclick = event => {
          event.stopPropagation();
          const index = Number(button.dataset.emActions);
          const row = rows[index];
          const remove = () => {
            if (row.manual) annual.manual.splice(index - sourceRows.length, 1);
            else annual.excluded.add(row.sourceKey);
          };
          popup(button, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>', action => {
            if (action === 'edit') {
              openAddEmission(null, annual.period, edited => {
                const fields = ['fuelKey', 'category', 'activity', 'sourceType', 'sourceClass', 'sourceName', 'amount', 'diff'];
                if (fields.every(key => (edited[key] ?? '') === (row[key] ?? ''))) return;
                if (row.manual) annual.manual[index - sourceRows.length] = { ...edited, manual: true };
                else { remove(); annual.manual.push({ ...edited, manual: true }); }
                render();
              }, false, true, row);
            } else { remove(); render(); }
          });
        };
      });
    }
    if (annual.tab === 'distance') {
      $('.annual-distance-fields', dialog.el).oninput = ({ target }) => {
        if (target.validity.valid) {
          annual.measurements[target.dataset.afMeasure] = target.value ? target.valueAsNumber : null;
          const sums = annualMeasurements(annual.measurements, source, annual.discriminateIce);
          dialog.el.querySelectorAll('[data-af-measure-total]').forEach(output => {
            output.value = annualNumber(sums[output.dataset.afMeasureTotal]);
          });
        }
        refreshButtons();
      };
    }
    if (annual.tab === 'totals') {
      $('.annual-totals-tabs', dialog.el).onclick = event => {
        const button = event.target.closest('[data-af-regime]');
        if (!button || annual.saving) return;
        annual.regime = button.dataset.afRegime;
        render();
        $(`[data-af-regime="${annual.regime}"]`, dialog.el).focus();
      };
      $('.annual-totals', dialog.el).oninput = ({ target }) => {
        const { afOverride: key, afValue: field } = target.dataset;
        if (target.validity.valid) {
          const regime = field === 'storage' || field === 'utilisation' ? 'ccs' : annual.regime;
          const overrides = annual.overrides[regime] ??= {};
          const group = overrides[key] ??= {};
          if (target.value) group[field] = target.valueAsNumber;
          else delete group[field];
          const breakdown = annualRegimeTotals(rows, annual.regime, annual.overrides[annual.regime], annualGwp(gwpSource(), annual.regime));
          const outputs = new Map(breakdown.groups.map(group => [group.key, group]));
          outputs.set('total', breakdown.total);
          dialog.el.querySelectorAll('[data-af-output]').forEach(output => {
            const { afOutput, afValue } = output.dataset;
            const captured = annual.overrides.ccs?.[afOutput];
            output.value = annualNumber(afValue === 'ccs' ? (captured?.storage ?? 0) + (captured?.utilisation ?? 0) : outputs.get(afOutput)?.[afValue]);
          });
          $('.voyage-total-value', dialog.el).textContent = annualEmissionSummary(currentTotals());
        }
        refreshButtons();
      };
    }
    refreshButtons();
  }

  auto.onclick = () => {
    if (!validRange()) return;
    const range = bounds();
    const confirmation = modal('Automatic data filling confirmation', `<div class="annual-fill-message">
      <span class="annual-fill-icon" aria-hidden="true">!</span>
      <p>Automatic data filling includes voyages and port calls within the selected reporting dates.</p>
      <p>This action will replace the annual draft for this period.</p>
      <p id="afFillError" class="port-call-error" role="alert" hidden></p>
    </div>`, `<button class="btn" id="afConfirm">Confirm</button><button class="btn" id="afCancel">Cancel</button>`,
    { stacked: true, className: 'annual-fill-dialog' });
    const confirm = $('#afConfirm', confirmation.el);
    const errorMessage = $('#afFillError', confirmation.el);
    const parent = dialog.el.firstElementChild;
    const cancel = confirmation.close;
    confirmation.close = () => { cancel(); parent.inert = false; auto.focus(); };
    $('.modal-x', confirmation.el).onclick = confirmation.close;
    $('#afCancel', confirmation.el).onclick = confirmation.close;
    confirmation.el.addEventListener('click', event => {
      if (event.target === confirmation.el) confirmation.close();
    });
    parent.inert = true;
    confirm.focus();
    confirm.onclick = async () => {
      confirm.disabled = true;
      errorMessage.hidden = true;
      try {
        const filled = await api.previewAnnualEmissions(imo, range);
        if (!confirmation.el.isConnected) return;
        annual.source = { ...filled, automaticFill: true };
        annual.manual = [];
        annual.excluded.clear();
        annual.measurements = { ...filled.measurements };
        annual.overrides = {};
        annual.tab = 'co2';
        confirmation.close();
        showError();
        render();
      } catch (error) {
        errorMessage.textContent = error.message || 'Automatic data filling failed.';
        errorMessage.hidden = false;
        confirm.disabled = false;
      }
    };
  };
  control('afClose').onclick = dialog.close;
  save.onclick = async () => {
    if (save.disabled) return;
    annual.saving = true;
    refreshButtons();
    showError();
    try {
      const source = matchingSource();
      const item = await api.saveAnnualEmissions(imo, {
        ...bounds(), partial: annual.partial, discriminateIce: annual.discriminateIce,
        sourceIds: source?.sourceIds || [],
        automaticFill: source?.automaticFill ?? Boolean(source?.sourceIds?.length),
        excludedSourceKeys: source ? [...annual.excluded] : [],
        measurements: annual.measurements,
        totalsOverrides: annual.overrides,
        manualRows: annual.manual.map(row => ({
          fuelKey: row.fuelKey, mass: row.amount, machine: row.sourceClass, category: row.category,
          report: row.report, sourceType: row.sourceType, sourceName: row.sourceName, diff: row.diff,
          activity: ['Voyage', 'At berth', 'Movement', 'At anchorage', 'Port call'].includes(row.activity) ? row.activity : undefined,
        })),
      });
      dialog.close();
      onSave(item);
    } catch (error) {
      showError(error.message || 'Unable to save annual emissions.');
    } finally {
      annual.saving = false;
      refreshButtons();
    }
  };
  render();
  control('afPeriod').focus();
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
  $('#printBtn').onclick = () => pagePdf($('#view'), `Company ${c.name || ''}`, `company_${c.name || ''}`);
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
      <input type="file" id="docFile" class="hidden" accept=".pdf,.png,.jpg,.jpeg,.gif,.docx,.xlsx,.odt,.ods,.doc,.xls,.csv,.txt,.xml" multiple>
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

function procedureHtml(values, i, _all, rows = PROCEDURE_ROWS) {
  const editing = state.mpEdit === `proc-${i}`;
  return `
    <div class="section-title small">${PROCEDURE_TITLES[i]}</div>
    <table class="kv">${rows.map((label, j) => `<tr><td class="kv-k">${esc(label)}</td><td>${editing
      ? `<textarea data-proc="${i}" data-j="${j}" rows="${j === 3 ? 6 : 1}">${esc(values[j])}</textarea>`
      : esc(values[j]).replace(/\n/g, '<br>')}</td></tr>`).join('')}</table>
    <div class="formbtns">${editing
      ? `<button class="btn wide" data-proc-save="${i}">Save</button><button class="btn wide" data-mp-cancel>Cancel</button>`
      : `<button class="btn wide" data-proc-edit="${i}">Edit</button>`}</div>`;
}

// Generic single procedure stored on the plan under `key` (an array in PROCEDURE_ROWS order).
function procBlock(title, values, key, rows = PROCEDURE_ROWS) {
  const editing = state.mpEdit === key;
  return `
    <div class="section-title small">${title}</div>
    <table class="kv">${rows.map((label, j) => `<tr><td class="kv-k">${esc(label)}</td><td>${editing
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
      return '<p class="mp-note">On-board CO₂ capture (CCS), utilisation (CCU) units and the fate of the captured CO₂ are declared here, in accordance with the EU MRV Regulation.</p>' +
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
  // Bar: Ship → gemi sayfası; Monitoring Plan → bu MP; Reports → gemi sayfasındaki ER menüsüyle aynı
  $('#toShip').onclick = () => { location.hash = `#private/myfleet/ship/${encodeURIComponent(s.imo)}/edit/ship`; };
  $('#mpMenu').onclick = e => {
    e.stopPropagation();
    popup(e.currentTarget, '<div class="item" data-go="mrv">MRV Monitoring Plan</div>', () => {
      location.hash = `#private/myfleet/ship/${s.id}/monitoring-plan/${s.mpId}/mp-particulars`;
    });
  };
  $('#reportsMenu').onclick = e => { e.stopPropagation(); openShipEmissionReportMenu(e.currentTarget, String(s.imo)); };
  view.querySelectorAll('[data-mp-action]').forEach(b => b.onclick = () => {
    const action = b.dataset.mpAction;
    if (action === 'Print to PDF') return pagePdf($('#view'), `Monitoring Plan ${mp.ship.name || ''}`);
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


/* ===================== Monitoring Plan (THETIS) — gerçek plan: MRV ve Fuel EU =====================
   My Fleet › Actions › MRV / FEU Monitoring Plan. Durum makinesi: Draft → Submitted to Verifier → Assessed | Under Revision;
   Assessed → (1 yıl, sistem) Outdated → Revalidate → Assessed; Draft / Under Revision → Delete. Her durum değişikliği yeni sürüm. */
const MP_STATUS_EN = {
  Taslak: 'Draft', Dogrulayicida: 'Submitted to Verifier', Degerlendirildi: 'Assessed', Revizyonda: 'Under Revision',
  GuncelligiYitirdi: 'Superseded', IdareyeSunuldu: 'Submitted to Admin Authority', Eskidi: 'Outdated', Silindi: 'Deleted',
};
const MP_TRIG_EN = {
  XmlYuklendi: 'Uploaded through XML',
  Klonlandi: 'Cloned',
  Olusturuldu: 'Created', SurumDegisimi: 'New version created', DogrulayiciyaGonder: 'Submitted to Verifier', Degerlendir: 'Assessed',
  RevizyonIste: 'Sent back for revision', RevizyonaAl: 'Plan revised', IdareyeSun: 'Submitted to Admin Authority',
  YenidenDogrula: 'Revalidated', Sil: 'Deleted', Eskit: 'Outdated (1 year after assessment)',
};
const MP_REGIME = {
  Mrv: { code: 'MRV', title: 'MRV Monitoring Plan', status: 'MRV MP status', company: 'MRV Company', verifier: 'MRV Verifier', planStatus: 'Monitoring plan status' },
  FuelEu: { code: 'FEU', title: 'Fuel EU Monitoring Plan', status: 'FEU MP status', company: 'FEU Company', verifier: 'FEU Verifier', planStatus: 'Fuel EU Monitoring plan status' },
};
// THETIS Fuel EU MP sekmeleri (MRV'den farklı: Fuel consumers, Substitute sources of energy, Assessment)
const FEU_MP_TABS = [
  ['mp-particulars', 'MP<br>particulars'], ['ship', 'Ship'], ['company', 'Company'], ['measuring-equipment', 'Measuring<br>equipment'],
  ['fuel-consumers', 'Fuel<br>consumers'], ['fuel-tanks', 'Fuel<br>tanks'], ['fuel-types', 'Fuel types<br>and EF'], ['fuel-consumption', 'Fuel<br>consump.'],
  ['ccs-ccu', 'CCS and CCU'], ['substitute', 'Substitute sources<br>of energy'], ['navigation', 'Navigation'], ['control-activities', 'Control<br>activities'],
  ['further-info', 'Further<br>info.'], ['assessment', 'Assessment'], ['mp-revision', 'MP<br>revision'], ['docs', 'Docs'],
];
// THETIS v7 MRV MP sekmeleri (Non conformities yerine Assessment)
const MRV_MP_TABS = [
  ['mp-particulars', 'MP<br>particulars'], ['ship', 'Ship'], ['company', 'Company'], ['measuring-equipment', 'Measuring<br>equipment'],
  ['emission-sources', 'Emission<br>sources'], ['fuel-tanks', 'Fuel<br>tanks'], ['fuel-types', 'Fuel types<br>and EF'], ['fuel-consumption', 'Fuel<br>consump.'],
  ['ccs-ccu', 'CCS and CCU'], ['navigation', 'Navigation'], ['cargo', 'Cargo'], ['control-activities', 'Control<br>activities'],
  ['further-info', 'Further<br>info.'], ['assessment', 'Assessment'], ['mp-revision', 'MP<br>revision'], ['docs', 'Docs'],
];
// Fuel consumers tablosu (THETIS v7 sütunları)
const fuelConsumersTable = () => ({
  label: 'Fuel consumers', singular: 'fuel consumer', variant: 'er-sources-grid',
  fields: [
    ['number', 'Number ↑', 100], ['identification', 'Identification', 200, true], ['sourceClass', 'Emission Source Class', 200],
    ['fuelTypes', 'Slip Defined by user<br>Potential fuel types to be used | Legal Framework', 1000, false, true],
    ['monitoringMethod', 'Monitoring method', 200], ['equipmentDescription', 'Measuring<br>equipment description', 1000, false, true],
    ['uncertainty', 'Level of<br>uncertainty +/- [%]', 100],
  ],
});
// Plan tablosu: satır Actions (Edit/Delete) var, "Load table from MP" yok
const planTableHtml = (table, items, editable) => {
  const html = monitoringTableHtml(table, items, true, true).replace(/<button[^>]*data-monitoring-import[^>]*>[^<]*<\/button>/, '');
  return editable ? html : html.replace('data-monitoring-add>', 'data-monitoring-add disabled>');
};
// Prosedür / bölüm metinleri (bu oturumda tutulur)
const MP_EXTRA_PROCS = {
  'emission-sources': [['srcProc', 'Procedures, systems and responsibilities used to update CO<sub>2</sub> emission sources']],
  'fuel-consumers': [['consumerProc', 'Procedures, systems and responsibilities used to update the completeness of fuel consumers']],
  navigation: [['distProc', 'Procedures for determining and recording the distance travelled per voyage'],
    ['timeProc', 'Procedures for determining and recording the time spent at sea from berth to berth']],
  cargo: [['cargoProc', 'Procedures for determining and recording the cargo carried and the transport work']],
  'control-activities': [['qaProc', 'Quality assurance and reliability of information technology'],
    ['reviewProc', 'Internal reviews and validation of data'], ['correctProc', 'Corrections and corrective actions'],
    ['outsourceProc', 'Outsourced activities'], ['docProc', 'Documentation']],
  'further-info': [['furtherProc', 'Further information']],
  substitute: [['subProc', 'Procedures for monitoring the substitute sources of energy']],
};
// THETIS MRV MP prosedür satırları (v2: "Description of EU MRV procedures if not already existing outside the MP")
const MP_PROC_ROWS = PROCEDURE_ROWS.map((l, j) => j === 3 ? 'Description of EU MRV procedures if not already existing outside the MP' : l);
const mpProcs = (tab, mp) => (MP_EXTRA_PROCS[tab] || []).map(([key, title]) => { mp[key] ||= emptyProc(); return procBlock(title, mp[key], key, MP_PROC_ROWS); }).join('');
// MRV MP › Navigation / Cargo: THETIS alt sekmeleri ve bloklar (satır etiketleri, varsayılan başlıklar)
const MP_GAP_ROWS = ['Title of method', 'Formulae used', 'Description of method to treat data gaps',
  'Name of person or position responsible for this method', 'Data sources', 'Location where records are kept', 'Name of IT system used (where applicable)'];
const mpActRows = what => ['Title of procedure', 'Reference to existing procedure', 'Version of existing procedure',
  `Description of EU MRV procedures (including ${what}) if not already existing outside the MP`,
  'Name of person or position responsible for this procedure', 'Formulae and data sources', 'Location where records are kept', 'Name of IT system used (where applicable)'];
const MP_CARGO_ROWS = ['Title of procedure', 'Reference to existing procedure', 'Version of existing procedure',
  'Description of EU MRV procedures (including recording and determining the amount of cargo carried and/or the number of passengers and the use of default values for the mass of cargo units, if applicable) if not already existing outside the MP',
  'Unit of cargo/passengers', 'Name of person or position responsible for this procedure', 'Formulae and data sources', 'Location where records are kept', 'Name of IT system used (where applicable)'];
const MP_EXEMPT_ROWS = ["Minimum number of expected voyages per reporting period falling under the scope of the EU MRV Regulation according to the ship's schedule",
  'Do all voyages either start or end at a port under the jurisdiction of a Member State?',
  'Conditions of exemption related to Article 9(2) fulfilled'];
// key → [başlık, satırlar, varsayılan değerler, tablo sınıfı]
const MP_BLOCKS = {
  navExempt: ['Conditions of exemption related to Article 9(2)', MP_EXEMPT_ROWS, []],
  navVoyages: ['Procedures for recording and safeguarding completeness of the list of voyages', mpActRows('recording and safeguarding completeness of the list of voyages'), ['Recording and safeguarding completeness of the list of voyages']],
  navDistance: ['Procedures for recording and determining the distance per voyage', mpActRows('recording and determining the distance per voyage'), ['Recording and determining the distance per voyage']],
  navTime: ['Procedures for recording and determining the time spent at sea', mpActRows('recording and determining the time spent at sea'), ['Recording and determining the time spent at sea']],
  navGapDist: ['Methods to be used to treat data gaps regarding distance travelled', MP_GAP_ROWS, ['Method to treat data gaps regarding distance travelled'], 'mp-kv-gap'],
  navGapTime: ['Methods to be used to treat data gaps regarding time spent at sea', MP_GAP_ROWS, ['Method to treat data gaps regarding time spent at sea'], 'mp-kv-gap'],
  cargoAmount: ['Amount of cargo carried &amp; Number of passengers', MP_CARGO_ROWS, ['Recording and determining the amount of cargo carried and/ or the number of passengers', '', '', '', 'dwt carried, m tonnes'], 'mp-kv-cargo'],
  cargoGap: ['Methods to be used to treat data gaps regarding cargo carried', MP_GAP_ROWS, ['Method to treat data gaps regarding cargo carried'], 'mp-kv-gap'],
};
const MP_SUBTABS = {
  navigation: [['exemptions', 'Exemptions', ['navExempt']], ['voyages', 'Voyages', ['navVoyages']], ['distance', 'Distance', ['navDistance']],
    ['time', 'Time at sea', ['navTime']], ['gaps', 'Data Gaps', ['navGapDist', 'navGapTime']]],
  cargo: [['cargo', 'Cargo', ['cargoAmount']], ['gaps', 'Data Gaps', ['cargoGap']]],
};
const mpBlockValues = (mp, key) => {
  const [, rows, def] = MP_BLOCKS[key];
  if (!Array.isArray(mp[key])) mp[key] = rows.map((_, j) => def[j] || '');
  return mp[key];
};
function mpSubTabsHtml(tab, mp) {
  const subs = MP_SUBTABS[tab];
  const cur = subs.find(([k]) => k === state.mpSub) || subs[0];
  return `<div class="subtabs mp-subnav">${subs.map(([k, l]) => `<button data-sub="${k}"${k === cur[0] ? ' class="active"' : ''}>${l}</button>`).join('')}</div>`
    + cur[2].map(key => { const [title, rows, , cls] = MP_BLOCKS[key];
      const html = procBlock(title, mpBlockValues(mp, key), key, rows);
      return cls ? html.replace('<table class="kv">', `<table class="kv ${cls}">`) : html; }).join('');
}
// THETIS C16 "Upload MP through XML": Validate file (Validating…) → "Data upload validation" (hata varsa Submit file kapalı)
//   → Open log file → Submit file → "Data upload results"
function openMpXmlLog(r) {
  const errs = (r.log || []).filter(l => l.level === 'ERROR'), warns = (r.log || []).filter(l => l.level === 'WARNING');
  const block = (title, list) => list.length ? `<p class="mpx-h">${title}</p>${list.map(l => `<p class="mpx-line">${esc(l.message)}</p>`).join('')}` : '';
  const w = modal('Log file', errs.length || warns.length ? block('Errors', errs) + block('Warnings', warns) : '<p class="mpx-h">No Errors or Warnings</p>',
    '<button type="button" class="btn" id="mpxLogClose">Close</button>', { stacked: true, className: 'mp-xml-log' });
  $('#mpxLogClose', w.el).onclick = w.close;
}
async function mpXmlRead(file) {
  if (!/\.xml$/i.test(file.name)) throw new Error('Please select an XML file (.xml).');
  if (file.size > 5_000_000) throw new Error('The file is too large (maximum 5 MB).');
  try { return await file.text(); } catch (e) { throw new Error('The file could not be read. Please select it again.'); }
}
const mpxBusy = (dialogEl, text) => {
  const m = $('.modal', dialogEl); m.style.position = 'relative';
  m.insertAdjacentHTML('beforeend', `<div class="mpc-loading" role="status"><div><span class="mpc-spin"></span>${esc(text)}</div></div>`);
  return () => $('.mpc-loading', m)?.remove();
};
const mpxCounts = (r, done) => `<div class="mpx-sum">
    <p>${r.shipsFound} Ships found in My Fleet list</p><p>${r.shipsNotFound} Ships not found in My Fleet list</p>
    <p class="gap">${r.warnings} ${r.warnings === 1 ? 'Warning was' : 'Warnings were'} found</p><p>${r.errors} ${r.errors === 1 ? 'Error was' : 'Errors were'} found</p>
    <p class="gap">${r.newReady} New MP ${done ? 'added' : 'ready to be added'}</p><p>${r.discardedNew ?? r.discarded} New MP ${done ? 'discarded' : 'will be discarded'}</p>
    <p>${r.existingReady} Existing MP ${done ? 'updated' : 'ready to be updated'}</p>${r.discardedExisting
      ? `<p>${r.discardedExisting} Existing MP ${done ? 'discarded' : 'will be discarded'}</p>` : ''}
    ${(r.log || []).length ? '<p class="gap">Please check Log file for more details</p>' : ''}</div>`;
async function mpXmlValidate(file, regime, btn, uploadDialog) {
  let r;
  const done = mpxBusy(uploadDialog.el, 'Validating...');
  btn.disabled = true;
  try { r = await api.uploadMpXml({ fileName: file.name, content: await mpXmlRead(file), regime, submit: false }); }
  catch (e) { toast((e && e.message) || 'The file could not be validated.'); return; }
  finally { btn.disabled = false; done(); }
  const w = modal('Data upload validation', mpxCounts(r, false) + '<p class="er-create-error" id="mpxErr" role="alert" hidden></p>',
    `<span><button type="button" class="btn" id="mpxSubmit"${r.errors || !(r.newReady + r.existingReady) ? ' disabled' : ''}>Submit file</button><button type="button" class="btn" id="mpxLog">Open log file</button></span>
     <button type="button" class="btn" id="mpxClose">Close</button>`,
    { stacked: true, className: 'mp-xml-dialog' });
  $('#mpxClose', w.el).onclick = w.close;
  $('#mpxLog', w.el).onclick = () => openMpXmlLog(r);
  $('#mpxSubmit', w.el).onclick = async () => {
    const b = $('#mpxSubmit', w.el), err = $('#mpxErr', w.el); b.disabled = true; err.hidden = true;
    const stop = mpxBusy(w.el, 'Uploading...');
    let res;
    try { res = await api.uploadMpXml({ fileName: file.name, content: await mpXmlRead(file), regime, submit: true }); }
    catch (e) { stop(); b.disabled = false; err.textContent = (e && e.message) || 'The file could not be submitted.'; err.hidden = false; return; }
    stop(); w.close();
    const up = modal('Data upload results', mpxCounts(res.submitted ? res : { ...res, newReady: 0, existingReady: 0, discarded: res.plans }, true),
      '<button type="button" class="btn" id="mpxLog2">Open log file</button><button type="button" class="btn" id="mpxClose2">Close</button>',
      { stacked: true, className: 'mp-xml-dialog' });
    $('#mpxLog2', up.el).onclick = () => openMpXmlLog(res);
    $('#mpxClose2', up.el).onclick = up.close;
    // H62: yüklenen planların önbellekteki eski bölümleri atılır — plan açılınca sunucudaki yeni içerik görünür
    if (res.submitted) for (const k of Object.keys(MONITORING_PLANS)) if (k.startsWith('real-')) delete MONITORING_PLANS[k];
    await loadRealShips(CURRENT_ME);
    if (location.hash.startsWith('#private/myfleet') && !location.hash.includes('/ship/')) route();   // My Fleet MP Status güncellensin
  };
}
// MP mesaj panosu (THETIS): yakıt türleri tutarsızsa Error, gemi bilgileri Ship sayfasından farklıysa Warning
const mpKnownFuelCodes = () => MP_SOURCE_FUELS.map(f => (f.match(/\(([A-Z_]+)\)$/) || [])[1]).filter(Boolean);
const mpFuelCodes = text => String(text || '').split(/,\s*|\n/).map(v => {
  const m = v.match(/\(([A-Z_]+)\)\s*$/);
  if (m) return m[1];
  const t = v.split('|')[0].trim().toUpperCase();
  return mpKnownFuelCodes().includes(t) ? t : '';
}).filter(Boolean);
function mpContentMessages(mp, sources, ship) {
  const out = [];
  const used = new Set([...(sources || []).flatMap(x => mpFuelCodes(x.fuelTypes)), ...(mp.tanks || []).flatMap(t => mpFuelCodes(t.fuelTypes))]);
  const declared = new Set((mp.fuelTypes || []).map(f => (String(f.type).match(/\(([A-Z_]+)\)$/) || [])[1]).filter(Boolean));
  if ((used.size || declared.size) && ([...used].some(c => !declared.has(c)) || [...declared].some(c => !used.has(c))))
    out.push(['err', 'Fuel type(s) identified in the Emission Sources table and in the Fuel types and EF table are not in line.']);
  const sys = shipParticulars(ship), norm = v => String(v ?? '').trim().toLowerCase();
  const diff = [['Name', mp.ship?.name, ship.name], ['Ship type', mp.ship?.type, ship.type], ['Flag', mp.ship?.flag, ship.flag],
    ['Gross tonnage', mp.ship?.gt, sys.ship.gt], ['Shipowner', mp.owner?.name, sys.owner.name]]
    .filter(([, a, b]) => norm(a) && norm(b) && norm(a) !== norm(b)).map(([k]) => k);
  if (diff.length) out.push(['warn', `The following ship particulars are different from those recorded in the Ship page: [${diff.join(', ')}]`]);
  return out;
}
// MRV MP › Clone (THETIS): 1. Select sections to Clone · 2. Select ships · 3. Confirmation
const MP_CLONE_COLS = feu => [
  [['company', 'Company'], ['fuelTanks', 'Fuel tanks'],
    ['grpNav', 'Navigation', [['navExemptions', 'Exemptions'], ['navVoyages', 'Voyages'], ['navDistance', 'Distance'], ['navTime', 'Time at sea'], ['navGaps', 'Data Gaps']]],
    ['furtherInfo', 'Further information']],
  [['emissionSources', feu ? 'Fuel consumers' : 'CO<sub>2</sub> emission sources'], ['fuelTypes', 'Fuel type and emission fact.'],
    ...(feu ? [] : [['grpCargo', 'Cargo', [['cargoMain', 'Cargo (main)'], ['cargoGaps', 'Data gaps']]]])],
  [['measuringEquipment', 'Measuring equipment'], ['grpFc', 'Fuel consumption', [['fuelConsumption', 'Fuel consumption (main)']]],
    ['controlActivities', 'Control activities']],
];
const MP_CLONE_STATUSES = ['Assessed', 'Draft', 'Outdated', 'Submitted to Verifier', 'Under Revision'];
// Kısa süreli "Success!" mesajı (sayfa yeniden çizilse de görünür kalır)
function mpFlash(html) {
  document.querySelectorAll('.mpc-flash').forEach(x => x.remove());
  const el = document.createElement('div');
  el.className = 'cfg-band ok cfg-band-x mpc-flash'; el.setAttribute('role', 'status');
  el.innerHTML = `${html}<button type="button" class="cfg-band-close" aria-label="Close">×</button>`;
  document.body.appendChild(el);
  el.querySelector('button').onclick = () => el.remove();
  setTimeout(() => el.remove(), 12000);
}
function openMpCloneDialog({ planId, regime, imo, versionId = null, after }) {
  const feu = regime === 'FuelEu';
  const item = ([key, label, kids]) => kids
    ? `<div class="mpc-it grp"><label><input type="checkbox" data-grp="${key}"><span>${label}</span></label><button type="button" class="mpc-exp" data-exp="${key}" title="Expand panel" aria-label="Expand panel">+</button></div>
       <div class="mpc-kids" data-kids="${key}" hidden>${kids.map(([k, l]) => `<label><input type="checkbox" data-sec="${k}" data-parent="${key}"><span>${l}</span></label>`).join('')}</div>`
    : `<div class="mpc-it"><label><input type="checkbox" data-sec="${key}"><span>${label}</span></label></div>`;
  const body = `<div class="mpc">
    <div class="mpc-h">1. Select sections to Clone</div>
    <div class="mpc-secs">${MP_CLONE_COLS(feu).map(col => `<div class="mpc-col">${col.map(item).join('')}</div>`).join('')}</div>
    <div class="mpc-h">2. Select ships</div>
    <div class="mpc-filter"><label for="mpcQ">Ship</label><input id="mpcQ" placeholder="Smart search on IMO &amp; Name" autocomplete="off">
      <label>Exclude ships with MP status</label>${msHtml('mpcEx', MP_CLONE_STATUSES, ['Submitted to Verifier', 'Assessed'])}
      <button type="button" class="btn" id="mpcSearch">Search</button></div>
    <div class="mpc-ships"><table class="grid mpc-grid"><thead><tr><th class="c"><input type="checkbox" id="mpcAll" aria-label="Select all ships"></th>
      <th>IMO</th><th>Alert</th><th>Name <span class="arrow">↑</span></th><th>Flag</th><th>Ship type</th><th>MP status</th></tr></thead><tbody id="mpcRows"></tbody></table>
      <div class="pager">${pagerHtml(1, 1, true)}<span class="right" id="mpcCount"></span></div></div>
    <div class="mpc-h">3. Confirmation</div>
    <label class="mpc-chk"><input type="checkbox" id="mpcAck"> I acknowledge that Clone action will overwrite selected sections of the MP of the selected ships.</label>
    <label class="mpc-chk"><input type="checkbox" id="mpcVer"> Generate new version of the MP document for the cloned ship(s)</label>
    <p class="er-create-error" id="mpcErr" role="alert" hidden></p></div>`;
  const w = modal('Clone', body, '<button type="button" class="btn" id="mpcGo" disabled>Clone</button><button type="button" class="btn" id="mpcNo">Cancel</button>',
    { className: 'mp-clone-dialog' });
  const root = w.el, go = $('#mpcGo', root);
  $('#mpcNo', root).onclick = w.close;
  const ex = $('#mpcEx', root); bindMs(ex);
  root.addEventListener('click', () => root.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; }));
  const secs = () => [...root.querySelectorAll('[data-sec]:checked')].map(x => x.dataset.sec);
  const selected = new Set();
  const valid = () => { go.disabled = !(secs().length && selected.size && $('#mpcAck', root).checked); };
  // 1. bölümler: grup ↔ alt bölümler, CO2 kaynakları / yakıt tankları → ölçüm ekipmanı zorunlu
  const eqBox = $('[data-sec="measuringEquipment"]', root);
  const syncSecs = () => {
    root.querySelectorAll('[data-grp]').forEach(g => {
      const kids = [...root.querySelectorAll(`[data-parent="${g.dataset.grp}"]`)], on = kids.filter(k => k.checked).length;
      g.checked = on === kids.length; g.indeterminate = on > 0 && on < kids.length;
    });
    const forced = ['emissionSources', 'fuelTanks'].some(k => $(`[data-sec="${k}"]`, root)?.checked);
    if (forced) eqBox.checked = true;
    eqBox.disabled = forced;
    valid();
  };
  root.querySelectorAll('[data-grp]').forEach(g => g.onchange = () => {
    root.querySelectorAll(`[data-parent="${g.dataset.grp}"]`).forEach(k => { k.checked = g.checked; });
    syncSecs();
  });
  root.querySelectorAll('[data-sec]').forEach(x => { x.onchange = syncSecs; });
  root.querySelectorAll('[data-exp]').forEach(b => b.onclick = () => {
    const kids = $(`[data-kids="${b.dataset.exp}"]`, root);
    kids.hidden = !kids.hidden; b.textContent = kids.hidden ? '+' : '−';
    b.title = kids.hidden ? 'Expand panel' : 'Collapse panel';
  });
  // 2. gemiler: filodaki diğer gemiler; MP durum filtresi + akıllı arama (Search ile uygulanır)
  const statusOf = x => { const p = (x._mpPlans || {})[regime]; return p ? (MP_STATUS_EN[p.status] || p.status) : ''; };
  const pool = SHIPS.filter(x => (x._imo || x.imo) && String(x._imo || x.imo) !== String(imo))
    .sort((a, b) => String(a.name || '').localeCompare(String(b.name || '')));
  let rows = [];
  const drawRows = () => {
    $('#mpcRows', root).innerHTML = rows.length ? rows.map(x => {
      const id = String(x._imo || x.imo), on = selected.has(id);
      const noVer = !(x._assignments || []).some(a => a.regime === regime);
      const alerts = (x.alert ? `<span class="mpc-warn" data-tip="${esc(x.alert)}" title="${esc(x.alert)}">⚠</span>` : '')
        + (noVer ? `<span class="mpc-info" title="Ship ${esc(x.name)} has no ${feu ? 'FEU' : 'MRV'} verifier assigned">i</span>` : '');
      return `<tr${on ? ' class="sel"' : ''}><td class="c"><input type="checkbox" data-imo="${esc(id)}"${on ? ' checked' : ''} aria-label="Select ${esc(x.name)}"></td>
        <td>${esc(id)}</td><td class="mpc-al">${alerts}</td><td>${esc(x.name)}</td><td class="mpc-flag">${flag(x.flag)}</td>
        <td><div class="mpc-ell" data-tip="${esc(x.type)}">${esc(x.type)}</div></td><td>${esc(statusOf(x))}</td></tr>`;
    }).join('') : '<tr class="empty"><td colspan="7" class="none">No records found!</td></tr>';
    $('#mpcCount', root).textContent = rows.length ? `Displaying 1 - ${rows.length} of ${rows.length}` : 'No data to display';
    $('#mpcAll', root).checked = rows.length > 0 && rows.every(x => selected.has(String(x._imo || x.imo)));
    root.querySelectorAll('[data-imo]').forEach(c => c.onchange = () => {
      if (c.checked) selected.add(c.dataset.imo); else selected.delete(c.dataset.imo);
      c.closest('tr').classList.toggle('sel', c.checked);
      $('#mpcAll', root).checked = rows.every(x => selected.has(String(x._imo || x.imo)));
      valid();
    });
  };
  const search = () => {
    const q = $('#mpcQ', root).value.trim().toLowerCase(), skip = msValues(ex);
    rows = pool.filter(x => !skip.includes(statusOf(x))
      && (!q || String(x._imo || x.imo).includes(q) || String(x.name || '').toLowerCase().includes(q)));
    drawRows();
  };
  $('#mpcSearch', root).onclick = search;
  $('#mpcQ', root).onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); search(); } };
  $('#mpcAll', root).onchange = e => {
    rows.forEach(x => { const id = String(x._imo || x.imo); if (e.target.checked) selected.add(id); else selected.delete(id); });
    drawRows(); valid();
  };
  $('#mpcAck', root).onchange = valid;
  search();
  // Clone → uygun olmayan gemilerin atılacağı uyarısı → Confirm → Loading… → Success
  go.onclick = () => {
    if (go.disabled) return;
    const warn = modal('Warning message on discarding ships not eligible for cloning', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
      <p>Ships with MP status <b>Assessed</b> or <b>Submitted to Verifier</b> cannot be overwritten and will be discarded.</p>
      <p>Ships that are not eligible for creating a Monitoring Plan will be discarded.</p>
      <p>Please confirm the operation or revise your selection</p></div>`,
      '<button type="button" class="btn" id="mpcWYes">Confirm</button><button type="button" class="btn" id="mpcWNo">Cancel</button>',
      { stacked: true, className: 'mp-proc-dialog' });
    $('#mpcWNo', warn.el).onclick = warn.close;
    $('#mpcWYes', warn.el).onclick = async () => {
      warn.close();
      const modalEl = $('.modal', root), err = $('#mpcErr', root);
      modalEl.insertAdjacentHTML('beforeend', '<div class="mpc-loading" role="status"><div><span class="mpc-spin"></span>Loading...</div></div>');
      err.hidden = true; go.disabled = true;
      try {
        const r = await api.clonePlanTo(planId, { imos: [...selected], sections: secs(), generateVersion: $('#mpcVer', root).checked, versionId });
        w.close();
        await loadRealShips(CURRENT_ME);
        const names = list => list.map(x => esc(`${x.name || ''} (${x.imo})`)).join(', ');
        mpFlash(r.cloned.length
          ? `<b>✓ Success!</b> Monitoring Plan cloned to ${names(r.cloned)}.${r.discarded.length ? ` Discarded: ${names(r.discarded)}.` : ''}`
          : `<b>Info!</b> No ship was cloned. Discarded: ${names(r.discarded)}.`);
        after?.();
      } catch (e) {
        $('.mpc-loading', root)?.remove(); valid();
        err.textContent = (e && e.message) || 'Could not clone the monitoring plan.'; err.hidden = false;
      }
    };
  };
}
// THETIS prosedür "Edit" penceresi: alt alta etiket + kutu; Save / Reset / Clear … Cancel
// CCS / CCU birimi ve ikame enerji kaynağı alanları (Number otomatik)
const CCS_FIELDS = [['ident', 'Identification', true], ['type', 'Type (CCS / CCU)', true, ['CCS', 'CCU']], ['method', 'Monitoring method', true],
  ['equip', 'Measuring equipment description'], ['unc', 'Level of uncertainty +/- [%]', false, null, 'number']];
const SUB_FIELDS = [['type', 'Type of energy source', true, ['Wind-assisted propulsion', 'Shore-side electricity', 'Solar energy', 'Other']],
  ['ident', 'Identification', true], ['method', 'Monitoring method', true], ['equip', 'Measuring equipment description']];
const SUB_COLS = [{ key: 'no', label: 'Number', sorted: true, w: 8 }, { key: 'type', label: 'Type of energy source', w: 22 },
  { key: 'ident', label: 'Identification', w: 20 }, { key: 'method', label: 'Monitoring method', w: 20 }, { key: 'equip', label: 'Measuring<br>equipment description', w: 22 }];
function openMpRowDialog(title, fields, row, save) {
  const ro = !save;
  const w = modal(title, `<form class="mp-proc-form" id="mpRowForm" novalidate>${fields.map(([k, l, req, opts, type]) => `<label for="mpRow-${k}">${esc(l)}${req ? ' *' : ''}</label>${opts
      ? `<select id="mpRow-${k}"${ro ? ' disabled' : ''}><option value=""></option>${opts.map(o => `<option${o === row[k] ? ' selected' : ''}>${esc(o)}</option>`).join('')}</select>`
      : `<input id="mpRow-${k}" maxlength="500"${type ? ` type="${type}" min="0" step="0.1"` : ''} value="${esc(row[k] ?? '')}"${ro ? ' disabled' : ''}>`}`).join('')}
    <p class="er-create-error" id="mpRowErr" role="alert" hidden></p></form>`,
    `${ro ? '' : '<button type="button" class="btn" id="mpRowSave">Save</button>'}<button type="button" class="btn" id="mpRowClose">Close</button>`, { className: 'mp-proc-dialog' });
  $('#mpRowClose', w.el).onclick = w.close;
  if (ro) return;
  $('#mpRowSave', w.el).onclick = async () => {
    const err = $('#mpRowErr', w.el), b = $('#mpRowSave', w.el);
    const v = Object.fromEntries(fields.map(([k]) => [k, $(`#mpRow-${k}`, w.el).value.trim()]));
    const miss = fields.filter(([k, , req]) => req && !v[k]).map(([, l]) => l);
    if (miss.length) { err.textContent = `Please fill in the mandatory fields: ${miss.join(', ')}.`; err.hidden = false; return; }
    b.disabled = true; err.hidden = true;
    try { await save(v); w.close(); } catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
}
function openMpProcDialog(labels, values, save) {
  const body = `<form class="mp-proc-form" id="mpProcForm">${labels.map((l, j) =>
    `<label for="mpProc${j}">${esc(l)}</label><input id="mpProc${j}" data-j="${j}" maxlength="2000" value="${esc(values[j] || '')}">`).join('')}
    <p class="er-create-error" id="mpProcErr" role="alert" hidden></p></form>`;
  const w = modal('Edit', body, '<span><button type="button" class="btn" id="mpProcSave">Save</button><button type="button" class="btn" id="mpProcReset" disabled>Reset</button><button type="button" class="btn" id="mpProcClear">Clear</button></span><button type="button" class="btn" id="mpProcCancel">Cancel</button>',
    { className: 'mp-proc-dialog' });
  const inputs = [...w.el.querySelectorAll('#mpProcForm input')];
  const reset = $('#mpProcReset', w.el);
  const dirty = () => { reset.disabled = inputs.every((x, j) => x.value === (values[j] || '')); };
  inputs.forEach(x => x.addEventListener('input', dirty));
  reset.onclick = () => { inputs.forEach((x, j) => { x.value = values[j] || ''; }); dirty(); };
  $('#mpProcClear', w.el).onclick = () => { inputs.forEach(x => { x.value = ''; }); dirty(); };
  $('#mpProcCancel', w.el).onclick = w.close;
  $('#mpProcForm', w.el).onsubmit = e => { e.preventDefault(); $('#mpProcSave', w.el).click(); };
  $('#mpProcSave', w.el).onclick = async () => {
    const b = $('#mpProcSave', w.el), err = $('#mpProcErr', w.el); b.disabled = true; err.hidden = true;
    try { await save(inputs.map(x => x.value.trim())); w.close(); }
    catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
  inputs[0]?.focus();
}
// MP için zorunlu gemi bilgileri eksikse My Fleet'te ⚠ uyarısı ve MP/ER menüleri pasif (THETIS)
const shipMissingParticulars = s => [['Name', s.name], ['Ship type', s.type], ['Flag', s.flag]].filter(([, v]) => !String(v || '').trim()).map(([k]) => k);
const shipAlertText = s => `Monitoring Plan for ${s.name || s.imo} cannot be created due to missing mandatory ship particulars`;
// Sürüm: ana sürüm (yeni plan) + her durum değişikliği bir alt sürüm → "0.00", "0.01" …
const MP_ENTITY_EN = { Sirket: 'Company', Dogrulayici: 'Verifier', YetkiliIdare: 'Competent authority', SistemYonetimi: 'System' };
// THETIS: her durum değişikliği (Submit, Assess, Revise…) ve "Generate MP document version" bir belge sürümü üretir → 1.01, 1.02 …
const mpDocVersions = plan => plan.documentVersions || [];
const mpVersionLabel = plan => mpDocVersions(plan).slice(-1)[0]?.version || '0.00';
// Plan tablosu satırı — salt okunur görünüm (plan doğrulayıcıdayken / değerlendirildiğinde)
function viewMonitoringRow(table, item) {
  const w = modal(`View ${table.singular}`, `<div class="mp-row-view">${table.fields.map(([key, label]) =>
    `<span class="k">${label.replace(/<br>/g, ' ')}</span><span class="v">${esc(item?.[key] ?? '')}</span>`).join('')}</div>`,
    '<button type="button" class="btn" data-row-close>Close</button>', { className: 'er-equipment-dialog' });
  $('[data-row-close]', w.el).onclick = w.close;
}
// MRV MP › Emission sources: THETIS "CO₂ emission source" penceresi
const MP_SOURCE_TYPES = ['Main engine', 'Auxiliary engine', 'Boiler', 'Gas turbine', 'Inert gas generator', 'Other'];
const MP_SOURCE_FUELS = ['Diesel oil (MDO)', 'Ethanol (ETHANOL)', 'Gas oil (MGO)', 'Heavy fuel oil (HFO)', 'Light fuel oil (LFO)',
  'Liquefied natural gas (LNG)', 'Liquefied petroleum gas (Butane) (LPG_BUTANE)', 'Liquefied petroleum gas (Propane) (LPG_PROPANE)',
  'Methanol (METHANOL)', 'Other (OTHER)'];
const MP_MONITORING_METHODS = ['Method A: BDN and period stock takes of fuel tanks', 'Method B: Bunker fuel tank monitoring on-board',
  'Method C: Flow meters for applicable combustion processes', 'Method D: Direct CO2 emissions measurement'];
const MP_UNCERTAINTY_BASIS = ['Default values', 'Ship specific estimate'];
const MRV_SOURCES_TABLE = {
  label: 'Emission sources', singular: 'CO₂ emission source', variant: 'er-sources-grid mp-src-grid',
  display: (it, key) => {
    if (key === 'identification' && it.sourceType) {
      const sub = [it.name, it.identificationNumber].filter(Boolean).join(', ');
      return sub ? `${it.sourceType}\n(${sub})` : it.sourceType;
    }
    if (key === 'fuelTypes') return msSplit(it.fuelTypes).join('\n');
    return it[key];
  },
  fields: [
    ['number', 'Number <span class="sort-up">↑</span>'], ['identification', 'Identification'],
    ['fuelTypes', 'Potential fuel<br>types to be used'], ['monitoringMethod', 'Monitoring method'],
    ['equipmentDescription', 'Measuring<br>equipment description'], ['uncertainty', 'Level of<br>uncertainty +/- [%]'],
  ],
};
const msSplit = (v, sep = ', ') => String(v || '').split(sep).map(x => x.trim()).filter(Boolean);
// Çoklu seçim (THETIS: açılır liste + onay kutuları)
const msHtml = (id, options, selected, placeholder = '') => `<div class="mp-ms" id="${id}" data-ph="${esc(placeholder)}">
  <button type="button" class="mp-ms-btn"><span></span><i></i></button>
  <div class="mp-ms-list" hidden>${options.length ? options.map(o => `<label><input type="checkbox" value="${esc(o)}"${selected.includes(o) ? ' checked' : ''}> ${esc(o)}</label>`).join('')
    : '<span class="mp-ms-none">No records found!</span>'}</div></div>`;
function bindMs(root) {
  const btn = $('.mp-ms-btn', root), list = $('.mp-ms-list', root);
  const text = () => {
    const v = msValues(root);
    $('span', btn).textContent = v.length ? v.join(', ') : root.dataset.ph;
    btn.classList.toggle('ph', !v.length);
  };
  btn.onclick = e => {
    e.stopPropagation();
    const open = list.hidden;
    root.closest('.modal')?.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; });
    list.hidden = !open;
  };
  list.onclick = e => e.stopPropagation();
  list.onchange = () => { root.classList.remove('invalid'); text(); };
  text();
  return text;
}
const msValues = root => [...root.querySelectorAll('input:checked')].map(i => i.value);
// Eski serbest metin kayıtlar (ör. "HFO, MGO | MRV", "Method B – …") → pencere seçeneklerine eşlenir
const legacyPick = (text, options, key) => {
  const t = String(text || '').toUpperCase();
  return options.filter(o => { const k = key(o); return k && new RegExp(`(^|[^A-Z_])${k}([^A-Z_]|$)`).test(t); });
};
function openMpSourceDialog(item, equipment, save, readOnly = false) {
  const it = { ...(item || {}) };
  if (item && !it.sourceType) {
    it.name ||= it.identification || '';
    it.sourceType = MP_SOURCE_TYPES.find(t => it.name.toLowerCase().includes(t.toLowerCase())) || '';
    if (!msSplit(it.fuelTypes).some(f => MP_SOURCE_FUELS.includes(f)))
      it.fuelTypes = legacyPick(it.fuelTypes, MP_SOURCE_FUELS, o => o.match(/\(([A-Z_]+)\)$/)?.[1]).join(', ');
    if (!msSplit(it.monitoringMethod).some(m => MP_MONITORING_METHODS.includes(m)))
      it.monitoringMethod = MP_MONITORING_METHODS.filter(m => String(it.monitoringMethod || '').toUpperCase().includes(m.slice(0, 8).toUpperCase())).join(', ');
  }
  const eqNames = equipment.map(e => e.name).filter(Boolean);
  const num = (id, v, attrs) => `<input type="number" id="${id}" value="${esc(v ?? '')}" ${attrs}>`;
  const row = (label, ctrl, req) => `<label class="k">${label}${req ? ' *' : ''}</label><div class="c">${ctrl}</div>`;
  const body = `<form class="mp-src-form" id="mpSrcForm" novalidate>
    ${row('Type', `<select id="srcType"><option value=""></option>${MP_SOURCE_TYPES.map(t => `<option${t === it.sourceType ? ' selected' : ''}>${esc(t)}</option>`).join('')}</select>`, true)}
    ${row('Name', `<input id="srcName" maxlength="200" value="${esc(it.name || '')}">`)}
    ${row('Identification number', `<input id="srcIdNo" maxlength="100" value="${esc(it.identificationNumber || '')}">`)}
    ${row('Rating power [kW]', num('srcPower', it.ratingPower, 'min="0" step="any"'))}
    ${row('Specific fuel oil consumption [g / kW h]', num('srcSfoc', it.sfoc, 'min="0" step="any"'))}
    ${row('Year of installation', num('srcYear', it.installYear, `min="1900" max="${new Date().getFullYear()}" step="1"`))}
    <label class="k full" for="srcTech">Other technical description of emission source</label>
    <textarea id="srcTech" class="full" rows="3" maxlength="2000">${esc(it.technicalDescription || '')}</textarea>
    ${row('Potential fuel types to be used', msHtml('srcFuels', MP_SOURCE_FUELS, msSplit(it.fuelTypes), 'Fuel name or code'), true)}
    ${row('Monitoring method', msHtml('srcMethods', MP_MONITORING_METHODS, msSplit(it.monitoringMethod)), true)}
    <label class="k">Measuring equipment</label><div class="c help"><span class="mp-help" tabindex="0" aria-label="Help">?</span>${msHtml('srcEquip', eqNames, msSplit(it.equipmentDescription, '; '))}</div>
    <label class="k full">Level of uncertainty associated with fuel monitoring *</label>
    <div class="full mp-src-unc"><select id="srcUncB"><option value=""></option>${MP_UNCERTAINTY_BASIS.map(t => `<option${t === it.uncertaintyBasis ? ' selected' : ''}>${esc(t)}</option>`).join('')}</select>
      <span>+/-</span>${num('srcUnc', it.uncertainty, 'min="0" max="100" step="any"')}<span>%</span></div>
    <p class="er-create-error full" id="srcErr" role="alert" hidden></p></form>`;
  const foot = readOnly ? '<span></span><button type="button" class="btn" id="srcCancel">Close</button>'
    : '<span><button type="button" class="btn" id="srcSave">Save</button><button type="button" class="btn" id="srcReset">Reset</button></span><button type="button" class="btn" id="srcCancel">Cancel</button>';
  const w = modal('CO₂ emission source', body, foot, { className: 'mp-src-dialog' });
  const f = $('#mpSrcForm', w.el);
  const ms = ['#srcFuels', '#srcMethods', '#srcEquip'].map(id => bindMs($(id, f)));
  w.el.addEventListener('click', () => f.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; }));
  // "?" üstüne gelince Help kutusu
  const help = $('.mp-help', f); let tip = null;
  const showHelp = () => {
    if (tip) return;
    tip = document.createElement('div'); tip.className = 'mp-help-tip';
    tip.innerHTML = '<div class="h">Help<span>⊗</span></div><div class="b"><i>?</i>List of equipment as defined in the Measuring equipment tab</div>';
    document.body.appendChild(tip);
    const r = help.getBoundingClientRect();
    tip.style.left = `${Math.max(8, r.left - 200)}px`; tip.style.top = `${Math.max(8, r.top - tip.offsetHeight - 40)}px`;
  };
  const hideHelp = () => { tip?.remove(); tip = null; };
  help.addEventListener('mouseenter', showHelp); help.addEventListener('focus', showHelp);
  help.addEventListener('mouseleave', hideHelp); help.addEventListener('blur', hideHelp);
  const close = () => { hideHelp(); w.close(); };
  w.el.querySelector('.modal-x').onclick = close;
  $('#srcCancel', w.el).onclick = close;
  if (readOnly) { f.querySelectorAll('input, select, textarea, .mp-ms-btn').forEach(x => { x.disabled = true; }); return; }
  const snapshot = [...f.querySelectorAll('input, select, textarea')].map(x => [x, x.type === 'checkbox' ? x.checked : x.value]);
  $('#srcReset', w.el).onclick = () => {
    snapshot.forEach(([x, v]) => { if (x.type === 'checkbox') x.checked = v; else x.value = v; });
    f.querySelectorAll('.invalid').forEach(x => x.classList.remove('invalid'));
    $('#srcErr', f).hidden = true; ms.forEach(t => t());
  };
  f.addEventListener('input', e => e.target.classList?.remove('invalid'));
  $('#srcSave', w.el).onclick = async () => {
    const err = $('#srcErr', f);
    const val = id => $(id, f).value.trim();
    const fuels = msValues($('#srcFuels', f)), methods = msValues($('#srcMethods', f));
    const missing = [[$('#srcType', f), val('#srcType')], [$('#srcFuels', f), fuels.length], [$('#srcMethods', f), methods.length],
      [$('#srcUncB', f), val('#srcUncB')], [$('#srcUnc', f), val('#srcUnc')]].filter(([, v]) => !v).map(([el]) => el);
    missing.forEach(el => el.classList.add('invalid'));
    const bad = [...f.querySelectorAll('input[type="number"]')].filter(x => !x.checkValidity());
    bad.forEach(el => el.classList.add('invalid'));
    if (missing.length || bad.length) {
      err.textContent = missing.length ? 'Please fill in all mandatory fields (*).' : 'Please enter valid numeric values.';
      err.hidden = false; return;
    }
    const n = id => (val(id) === '' ? null : Number(val(id)));
    const name = val('#srcName'), idNo = val('#srcIdNo');
    const value = {
      number: '', identification: (name ? `${name}${idNo ? ` (${idNo})` : ''}` : idNo || val('#srcType')).slice(0, 200),
      sourceClass: it.sourceClass || '', sourceType: val('#srcType'), name, identificationNumber: idNo,
      ratingPower: n('#srcPower'), sfoc: n('#srcSfoc'), installYear: n('#srcYear'), technicalDescription: val('#srcTech'),
      fuelTypes: fuels.join(', '), monitoringMethod: methods.join(', '), equipmentDescription: msValues($('#srcEquip', f)).join('; '),
      uncertaintyBasis: val('#srcUncB'), uncertainty: val('#srcUnc'),
    };
    const b = $('#srcSave', w.el); b.disabled = true; err.hidden = true;
    try { await save(value); close(); }
    catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
}
// MRV MP › Fuel types and EF: THETIS "Fuel type and emission factor" penceresi (plan bölümü: fuelTypes)
const MP_FUEL_ORIGINS = ['Fossil fuel', 'Fossil oil fuel', 'Non-fossil fuel'];
const MP_FACTOR_REFS = ['Default (MEPC.245(66))', 'Defined by user'];
const MP_DENSITY_METHODS = ['Fuel supplier', 'Laboratory test', 'On-board measurement systems'];
// MEPC.245(66) varsayılan CO₂ emisyon faktörleri [t-CO₂/t-Fuel]
const MP_DEFAULT_EF = {
  'Diesel oil (MDO)': 3.206, 'Gas oil (MGO)': 3.206, 'Light fuel oil (LFO)': 3.151, 'Heavy fuel oil (HFO)': 3.114,
  'Liquefied natural gas (LNG)': 2.750, 'Liquefied petroleum gas (Butane) (LPG_BUTANE)': 3.030,
  'Liquefied petroleum gas (Propane) (LPG_PROPANE)': 3.000, 'Methanol (METHANOL)': 1.375, 'Ethanol (ETHANOL)': 1.913,
};
const MP_FUEL_EF_COLS = [
  { key: 'origin', label: 'Fuel origin', w: 20 }, { key: 'type', label: 'Fuel type', w: 20 }, { key: 'reference', label: 'Reference', w: 20 },
  { key: 'factor', label: 'Factor<br>[t-CO<sub>2</sub>/t-Fuel]', text: 'Factor [t-CO2/t-Fuel]', w: 10 },
  { key: 'density', label: 'Method for determination of density', w: 20 }];
const mpFuelTypeName = r => r.type === 'Other (OTHER)' && r.other ? r.other : r.type;
function openMpFuelTypeDialog(item, others, save, readOnly = false) {
  const it = item || {};
  const sel = (id, opts, v, ph = '') => `<select id="${id}"><option value="">${esc(ph)}</option>${opts.map(o => `<option${o === v ? ' selected' : ''}>${esc(o)}</option>`).join('')}</select>`;
  const row = (label, ctrl, req) => `<label class="k">${label}${req ? ' *' : ''}</label><div class="c">${ctrl}</div>`;
  const body = `<form class="mp-src-form mp-ft-form" id="mpFtForm" novalidate>
    ${row('Fuel origin', sel('ftOrigin', MP_FUEL_ORIGINS, it.origin), true)}
    ${row('Fuel type', sel('ftType', MP_SOURCE_FUELS, it.type, 'Fuel name or code'), true)}
    ${row('Other', `<input id="ftOther" maxlength="100" value="${esc(it.other || '')}">`)}
    ${row('Factor reference', sel('ftRef', MP_FACTOR_REFS, it.reference), true)}
    ${row('Factor [t-CO<sub>2</sub>/t-Fuel]', `<input type="number" lang="en" id="ftFactor" min="0" max="10" step="any" value="${esc(it.factor ?? '')}">`, true)}
    <label class="k full" for="ftMeth">Methodologies for determining the emission factors, including the methodologyfor sampling, methods of analysis and a description of the laboratories used,with the ISO 17025 accreditation of those laboratories, if any</label>
    <textarea id="ftMeth" class="full" rows="3" maxlength="2000">${esc(it.methodology || '')}</textarea>
    ${row('Method for determination of density of fuel bunkered', msHtml('ftDensity', MP_DENSITY_METHODS, msSplit(it.density)))}
    <p class="er-create-error full" id="ftErr" role="alert" hidden></p></form>`;
  const foot = readOnly ? '<span></span><button type="button" class="btn" id="ftClose">Close</button>'
    : '<button type="button" class="btn" id="ftSave">Save</button><button type="button" class="btn" id="ftClose">Close</button>';
  const w = modal('Fuel type and emission factor', body, foot, { className: 'mp-src-dialog' });
  const f = $('#mpFtForm', w.el);
  bindMs($('#ftDensity', f));
  w.el.addEventListener('click', () => f.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; }));
  $('#ftClose', w.el).onclick = w.close;
  const type = $('#ftType', f), other = $('#ftOther', f), ref = $('#ftRef', f), factor = $('#ftFactor', f), meth = $('#ftMeth', f);
  // Default → faktör MEPC.245(66) değeri, salt okunur; Defined by user → faktör ve metodoloji girilir
  const sync = fromChange => {
    other.disabled = type.value !== 'Other (OTHER)';
    if (other.disabled) other.value = '';
    const user = ref.value === 'Defined by user';
    factor.disabled = !user; meth.disabled = !user;
    if (ref.value === MP_FACTOR_REFS[0]) factor.value = MP_DEFAULT_EF[type.value] ?? '';
    else if (!user) factor.value = '';
    else if (fromChange && !factor.value) factor.value = MP_DEFAULT_EF[type.value] ?? '';
    if (!user) meth.value = '';
  };
  type.onchange = ref.onchange = () => sync(true);
  sync(false);
  if (readOnly) { f.querySelectorAll('input, select, textarea, .mp-ms-btn').forEach(x => { x.disabled = true; }); return; }
  f.addEventListener('input', e => e.target.classList?.remove('invalid'));
  f.addEventListener('change', e => e.target.classList?.remove('invalid'));
  $('#ftSave', w.el).onclick = async () => {
    const err = $('#ftErr', f);
    const missing = [$('#ftOrigin', f), type, ref, factor].filter(x => !x.value.trim());
    if (type.value === 'Other (OTHER)' && !other.value.trim()) missing.push(other);
    missing.forEach(x => x.classList.add('invalid'));
    const badFactor = factor.value && !(Number(factor.value) > 0 && factor.checkValidity());
    if (badFactor) factor.classList.add('invalid');
    if (missing.length || badFactor) {
      err.textContent = missing.length ? (ref.value === MP_FACTOR_REFS[0] && !factor.value ? 'No default emission factor exists for this fuel type. Select "Defined by user".' : 'Please fill in all mandatory fields (*).') : 'Please enter a valid emission factor.';
      err.hidden = false; return;
    }
    const value = { origin: $('#ftOrigin', f).value, type: type.value, other: other.value.trim(), reference: ref.value,
      factor: String(Number(factor.value)), methodology: meth.value.trim(), density: msValues($('#ftDensity', f)).join(', ') };
    if (others.some(o => o.origin === value.origin && mpFuelTypeName(o) === mpFuelTypeName(value))) {
      err.textContent = 'This fuel type is already in the table.'; err.hidden = false; return;
    }
    const b = $('#ftSave', w.el); b.disabled = true; err.hidden = true;
    try { await save(value); w.close(); }
    catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
}
// MRV MP › Measuring equipment: THETIS "Measuring equipment" penceresi
const MP_EQ_APPLIED = ['Emission Sources', 'Exhaust gas duct', 'Fuel line', 'Other', 'Tanks'];
const MRV_EQUIPMENT_TABLE = {
  label: 'Measuring equipment', singular: 'measurement equipment', variant: 'mp-eq-grid',
  fields: [['name', 'Measuring equipment'], ['appliedTo', 'Applied to'], ['technicalDescription', 'Technical description']],
};
// AppliedTo: "Tanks, Other (açıklama)" biçiminde saklanır
const mpEqApplied = text => {
  const picked = [], free = [];
  msSplit(text).forEach(v => {
    const m = v.match(/^Other \((.*)\)$/);
    if (m) { picked.push('Other'); free.push(m[1]); }
    else if (MP_EQ_APPLIED.includes(v)) picked.push(v);
    else free.push(v);
  });
  if (free.length && !picked.includes('Other')) picked.push('Other');
  return { picked, other: free.join(', ') };
};
function openMpEquipmentDialog(item, save, readOnly = false) {
  const it = item || {};
  const ap = mpEqApplied(it.appliedTo);
  const row = (label, ctrl, req) => `<label class="k">${label}${req ? ' *' : ''}</label><div class="c">${ctrl}</div>`;
  const body = `<form class="mp-src-form mp-eq-form" id="mpEqForm" novalidate>
    ${row('Name', `<input id="eqName" maxlength="200" value="${esc(it.name || '')}">`, true)}
    ${row('Applied to', msHtml('eqApplied', MP_EQ_APPLIED, ap.picked), true)}
    ${row('Other', `<input id="eqOther" maxlength="150" value="${esc(ap.other)}">`)}
    <label class="k top">Technical description</label><div class="c"><textarea id="eqTech" rows="3" maxlength="2000">${esc(it.technicalDescription || '')}</textarea></div>
    <p class="er-create-error full" id="eqErr" role="alert" hidden></p></form>`;
  const foot = readOnly ? '<span></span><button type="button" class="btn" id="eqCancel">Close</button>'
    : '<button type="button" class="btn" id="eqSave">Save</button><button type="button" class="btn" id="eqCancel">Cancel</button>';
  const w = modal('Measuring equipment', body, foot, { className: 'mp-src-dialog' });
  const f = $('#mpEqForm', w.el), other = $('#eqOther', f), applied = $('#eqApplied', f);
  const text = bindMs(applied);
  w.el.addEventListener('click', () => f.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; }));
  $('#eqCancel', w.el).onclick = w.close;
  // Other yalnız "Other" işaretliyken yazılabilir
  const sync = () => { other.disabled = !msValues(applied).includes('Other'); if (other.disabled) other.value = ''; };
  applied.addEventListener('change', sync); sync();
  if (readOnly) { f.querySelectorAll('input, textarea, .mp-ms-btn').forEach(x => { x.disabled = true; }); return; }
  f.addEventListener('input', e => e.target.classList?.remove('invalid'));
  $('#eqName', f).focus();
  $('#eqSave', w.el).onclick = async () => {
    const err = $('#eqErr', f), name = $('#eqName', f).value.trim(), picked = msValues(applied);
    const missing = [[$('#eqName', f), name], [applied, picked.length]].filter(([, v]) => !v).map(([el]) => el);
    if (picked.includes('Other') && !other.value.trim()) missing.push(other);
    missing.forEach(el => el.classList.add('invalid'));
    if (missing.length) { err.textContent = 'Please fill in all mandatory fields (*).'; err.hidden = false; return; }
    const appliedTo = picked.map(v => v === 'Other' ? `Other (${other.value.trim()})` : v).join(', ');
    if (appliedTo.length > 200) { err.textContent = 'Applied to is too long (max 200 characters).'; err.hidden = false; return; }
    const b = $('#eqSave', w.el); b.disabled = true; err.hidden = true;
    try { await save({ name, appliedTo, technicalDescription: $('#eqTech', f).value.trim() }); w.close(); }
    catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
  void text;
}
// THETIS doğrulama ipucu: boş zorunlu alanın altında "This field is required"
function mpReqTip(el) {
  document.querySelectorAll('.mp-req-tip').forEach(t => t.remove());
  if (!el) return;
  const r = el.getBoundingClientRect();
  const tip = document.createElement('div');
  tip.className = 'mp-req-tip'; tip.innerHTML = '<i>!</i>This field is required';
  tip.style.left = `${r.left}px`; tip.style.top = `${r.bottom + 4}px`;
  document.body.appendChild(tip);
  const off = () => { tip.remove(); el.removeEventListener('input', off); el.removeEventListener('change', off); };
  el.addEventListener('input', off); el.addEventListener('change', off);
  (el.querySelector?.('.mp-ms-btn') || el).focus?.();
}
// "?" yardım kutusu (Help)
function mpHelpTip(help, text) {
  let tip = null;
  const show = () => {
    if (tip) return;
    tip = document.createElement('div'); tip.className = 'mp-help-tip';
    tip.innerHTML = `<div class="h">Help<span>⊗</span></div><div class="b"><i>?</i>${esc(text)}</div>`;
    document.body.appendChild(tip);
    const r = help.getBoundingClientRect();
    tip.style.left = `${Math.max(8, r.left - 200)}px`; tip.style.top = `${Math.max(8, r.top - tip.offsetHeight - 40)}px`;
  };
  const hide = () => { tip?.remove(); tip = null; };
  help.addEventListener('mouseenter', show); help.addEventListener('focus', show);
  help.addEventListener('mouseleave', hide); help.addEventListener('blur', hide);
  return hide;
}
// MRV MP › Fuel tanks: THETIS "Fuel tank" penceresi (plan bölümü: tanks)
const MP_TANK_DENSITY = ['Fuel supplier', 'Laboratory test', 'Measurement systems'];
const MP_TANK_COLS = [
  { key: 'number', label: 'Number', sorted: true, w: 9 }, { key: 'identification', label: 'Identification', w: 17 },
  { key: 'fuelTypes', label: 'Potential fuel<br>types to be used', text: 'Potential fuel types to be used', w: 17 },
  { key: 'monitoringMethod', label: 'Monitoring method', w: 19 },
  { key: 'equipment', label: 'Measuring<br>equipment description', text: 'Measuring equipment description', w: 17 },
  { key: 'uncertainty', label: 'Level of<br>uncertainty +/- [%]', text: 'Level of uncertainty +/- [%]', w: 13 }];
const mpTankRow = t => ({ ...t, fuelTypes: msSplit(t.fuelTypes).join('\n'), monitoringMethod: msSplit(t.monitoringMethod).join('\n'),
  equipment: msSplit(t.equipment, '; ').sort((a, b) => a.localeCompare(b)).join('\n') });
function openMpTankDialog(item, equipment, save, readOnly = false) {
  const it = item || {};
  const eqNames = equipment.map(e => e.name).filter(Boolean);
  const row = (label, ctrl, req) => `<label class="k">${label}${req ? ' *' : ''}</label><div class="c">${ctrl}</div>`;
  const body = `<form class="mp-src-form" id="mpTankForm" novalidate>
    ${row('Identification', `<input id="tkId" maxlength="200" value="${esc(it.identification || '')}">`, true)}
    <label class="k full" for="tkTech">Other technical description of emission source</label>
    <textarea id="tkTech" class="full" rows="3" maxlength="2000">${esc(it.technicalDescription || '')}</textarea>
    ${row('Possible fuel types in tank', msHtml('tkFuels', MP_SOURCE_FUELS, msSplit(it.fuelTypes), 'Fuel name or code'), true)}
    ${row('Monitoring method', msHtml('tkMethods', MP_MONITORING_METHODS, msSplit(it.monitoringMethod)))}
    <label class="k">Measuring equipment</label><div class="c help"><span class="mp-help" tabindex="0" aria-label="Help">?</span>${msHtml('tkEquip', eqNames, msSplit(it.equipment, '; '))}</div>
    <label class="k full">Level of uncertainty associated with fuel monitoring *</label>
    <div class="full mp-src-unc"><select id="tkUncB"><option value=""></option>${MP_UNCERTAINTY_BASIS.map(t => `<option${t === it.uncertaintyBasis ? ' selected' : ''}>${esc(t)}</option>`).join('')}</select>
      <span>+/-</span><input type="number" lang="en" id="tkUnc" min="0" max="100" step="any" value="${esc(it.uncertainty ?? '')}"><span>%</span></div>
    <label class="k full">Method for determination of density of fuel in tank</label>
    <div class="full mp-ms-wide">${msHtml('tkDensity', MP_TANK_DENSITY, msSplit(it.density))}</div>
    <p class="er-create-error full" id="tkErr" role="alert" hidden></p></form>`;
  const foot = readOnly ? '<span></span><button type="button" class="btn" id="tkCancel">Close</button>'
    : '<span><button type="button" class="btn" id="tkSave">Save</button><button type="button" class="btn" id="tkReset">Reset</button></span><button type="button" class="btn" id="tkCancel">Cancel</button>';
  const w = modal('Fuel tank', body, foot, { className: 'mp-src-dialog' });
  const f = $('#mpTankForm', w.el);
  const ms = ['#tkFuels', '#tkMethods', '#tkEquip', '#tkDensity'].map(id => bindMs($(id, f)));
  w.el.addEventListener('click', () => f.querySelectorAll('.mp-ms-list').forEach(l => { l.hidden = true; }));
  const hideHelp = mpHelpTip($('.mp-help', f), 'List of equipment as defined in the Measuring equipment tab');
  const close = () => { hideHelp(); mpReqTip(null); w.close(); };
  w.el.querySelector('.modal-x').onclick = close;
  $('#tkCancel', w.el).onclick = close;
  if (readOnly) { f.querySelectorAll('input, select, textarea, .mp-ms-btn').forEach(x => { x.disabled = true; }); return; }
  const snapshot = [...f.querySelectorAll('input, select, textarea')].map(x => [x, x.type === 'checkbox' ? x.checked : x.value]);
  $('#tkReset', w.el).onclick = () => {
    snapshot.forEach(([x, v]) => { if (x.type === 'checkbox') x.checked = v; else x.value = v; });
    f.querySelectorAll('.invalid').forEach(x => x.classList.remove('invalid'));
    mpReqTip(null); $('#tkErr', f).hidden = true; ms.forEach(t => t());
  };
  f.addEventListener('input', e => e.target.classList?.remove('invalid'));
  f.addEventListener('change', e => e.target.classList?.remove('invalid'));
  $('#tkId', f).focus();
  $('#tkSave', w.el).onclick = async () => {
    const err = $('#tkErr', f), val = id => $(id, f).value.trim();
    const fuels = msValues($('#tkFuels', f));
    const missing = [[$('#tkId', f), val('#tkId')], [$('#tkFuels', f), fuels.length], [$('#tkUncB', f), val('#tkUncB')], [$('#tkUnc', f), val('#tkUnc')]]
      .filter(([, v]) => !v).map(([el]) => el);
    missing.forEach(el => el.classList.add('invalid'));
    if (missing.length) { mpReqTip(missing[0]); return; }
    if (!$('#tkUnc', f).checkValidity()) { $('#tkUnc', f).classList.add('invalid'); err.textContent = 'Please enter a value between 0 and 100.'; err.hidden = false; return; }
    const value = { number: it.number, identification: val('#tkId'), technicalDescription: val('#tkTech'), fuelTypes: fuels.join(', '),
      monitoringMethod: msValues($('#tkMethods', f)).join(', '), equipment: msValues($('#tkEquip', f)).join('; '),
      uncertaintyBasis: val('#tkUncB'), uncertainty: String(Number(val('#tkUnc'))), density: msValues($('#tkDensity', f)).join(', ') };
    const b = $('#tkSave', w.el); b.disabled = true; err.hidden = true;
    try { await save(value); close(); }
    catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
}
// THETIS belge çıktıları: Actions › Download = resmi MP belgesi (o sürüm); Print to PDF = tüm sekmeler (resmi değil)
const MP_DOC_CSS = `body{font:12px "Open Sans",Verdana,Arial,sans-serif;margin:0;color:#222;background:#f2f2f2}
  .page{background:#fff;max-width:900px;margin:18px auto;padding:34px 40px 40px;box-shadow:0 1px 4px rgba(0,0,0,.15)}
  .hdr{display:flex;justify-content:space-between;gap:20px;align-items:flex-start}.hdr .org{font-size:22px;font-weight:700;color:#0b6f8a}
  .hdr .meta{font-size:11px;line-height:1.55;text-align:left}.top{display:flex;justify-content:space-between;font-size:11px;color:#444}
  h1{text-align:center;font-size:18px;font-weight:400;margin:28px 0 6px}.sub{text-align:center;font-size:15px;margin:0 0 30px}
  .disc{text-align:center;font-size:15px;margin:22px 40px}
  h2{font-size:12px;font-weight:400;text-transform:uppercase;border-bottom:1.5px solid #333;padding-bottom:5px;margin:30px 0 10px}
  .kv{display:grid;grid-template-columns:130px 1fr 150px 1fr;gap:6px 14px;font-size:12px}.kv .k{color:#555;font-size:10.5px;padding-top:1px}
  .kv.one{grid-template-columns:260px 1fr}.kv3{display:grid;grid-template-columns:repeat(3,60px 1fr);gap:6px 12px;font-size:12px}.kv3 .k{color:#555;font-size:10.5px}
  .mb{border:1px solid #333;padding:7px;font-size:10px;margin:14px 0}
  table{border-collapse:collapse;width:100%;margin-top:6px;font-size:11px}th,td{border:1px solid #c9d6dd;padding:4px 6px;text-align:left;vertical-align:top}th{background:#e8eff2;font-weight:400}
  @media print{body{background:#fff}.page{box-shadow:none;margin:0;max-width:none}}`;
const kvHtml = (pairs, cls = 'kv') => `<div class="${cls}">${pairs.map(([k, v]) => `<span class="k">${esc(k)}</span><span>${esc(v ?? '').replace(/\n/g, '<br>')}</span>`).join('')}</div>`;
function mpDocSections(plan, ship, mp) {
  const sh = mp.ship || {}, co = mp.company || {}, ct = mp.contact || {};
  return `<h2>Ship particulars</h2>${kvHtml([
      ['IMO', ship.imo || plan.imo], ['Flag', sh.flag || ship.flag], ['Name', sh.name || ship.name || plan.shipName], ['Ship type', sh.type || ship.type],
      ['Gross Tonnage', sh.gt], ['PSC Ship type', sh.psc], ['Deadweight', sh.dwt], ['Port of registry', sh.registry], ['Ice Class', sh.ice], ['Home port', sh.home],
      ['Technical efficiency', sh.eff], ['Classification Society', sh.classSoc], ['Other characteristics', sh.other], ['Shipowner', (mp.owner || {}).name || '-']])}
    <h2>Company</h2>${kvHtml([['Nature', co.nature], ['Name', co.name || plan.companyName], ['Number', co.number], ['Principal place of business', co.ppb],
      ['Address', co.address], ['City, Country', [co.city, co.country].filter(Boolean).join(', ')]])}
    <h2>Company contact person</h2>${kvHtml([['Title', ct.title], ['Job title', ct.jobTitle], ['Name', ct.name], ['Email', ct.email],
      ['Address', ct.address], ['Telephone', ct.phone]])}`;
}
function mpDocTables(plan, mp) {
  const feu = plan.regime === 'FuelEu';
  const table = (title, t, items) => `<h2>${esc(title)}</h2><table><thead><tr>${t.fields.map(([, l]) => `<th>${l}</th>`).join('')}</tr></thead>
    <tbody>${items.length ? items.map(it => `<tr>${t.fields.map(([k]) => `<td>${esc((t.display ? t.display(it, k) : it[k]) ?? '').replace(/\n/g, '<br>')}</td>`).join('')}</tr>`).join('')
      : `<tr><td colspan="${t.fields.length}">No records found!</td></tr>`}</tbody></table>`;
  const procs = (mp.procedures || []).map((p, i) => `<h2>${esc(PROCEDURE_TITLES[i])}</h2>${kvHtml(PROCEDURE_ROWS.map((l, j) => [l, p[j]]), 'kv one')}`).join('');
  return table('Measuring equipment', plan.regime === 'FuelEu' ? MEASURING_EQUIPMENT_TABLE : MRV_EQUIPMENT_TABLE, plan.equipment || [])
    + table(feu ? 'Fuel consumers' : 'Emission sources and fuel types used', feu ? fuelConsumersTable() : MRV_SOURCES_TABLE, plan.sources || [])
    + procs;
}
function openMpWindow(title, body) {
  htmlPdf(body, title, title);   // gerçek PDF belgesi
}
// Actions › Download: resmi izleme planı belgesi (o sürümün anlık görüntüsü)
function openMpDocument(plan, ship, R, doc, verifier, mp) {
  const feu = plan.regime === 'FuelEu';
  const name = ship.name || plan.shipName;
  const at = new Date(doc.at).toLocaleDateString('en-GB');
  openMpWindow(`${name} ${R.title} ${doc.version}`, `<div class="page">
    <div class="hdr"><div class="org">${esc(doc.entityType === 'Sirket' ? doc.entityName : plan.companyName || '')}</div>
      <div class="meta">${esc(plan.companyName || '')}<br>${verifier ? `Assessed by ${esc(verifier)}<br>` : ''}Version ${esc(doc.version)}, ${esc(at)}<br>MP Status <b>${esc(MP_STATUS_EN[doc.status] || doc.status)}</b></div></div>
    <h1>${esc(String(name).toUpperCase())} ${feu ? 'FUEL EU ' : ''}MONITORING PLAN</h1>
    <p class="sub">${feu ? 'In accordance with Regulation (EU) 2023/1805' : 'In accordance with EU Regulation 2015/757 as amended'}</p>
    <div class="kv3"><span class="k">Version No</span><span>${esc(doc.version)}</span><span class="k">Date</span><span>${esc(at)}</span>
      <span class="k">Status</span><span>${esc(MP_STATUS_EN[doc.status] || doc.status)}</span></div>
    <div class="kv" style="margin-top:10px"><span class="k">Observations</span><span style="grid-column:span 3">${esc(doc.observations || '')}</span></div>
    ${mpDocSections(plan, ship, mp)}${mpDocTables(plan, mp)}</div>`);
}
// Print to PDF: ekrandaki tüm sekmeler (resmi izleme planı DEĞİLDİR)
function printMpAllTabs(plan, ship, R, verifier, mp) {
  const name = ship.name || plan.shipName;
  const today = new Date().toLocaleDateString('en-GB');
  const status = MP_STATUS_EN[plan.status] || plan.status;
  openMpWindow(`${name} — ${R.title} (all tabs)`, `<div class="page">
    <div class="top"><span>${esc(name)} (${esc(ship.imo || plan.imo)})</span><span>${esc(today)}, MP Status <b>${esc(status)}</b></span></div>
    <p class="disc">This document may contain confidential information and shall not replace a ${plan.regime === 'FuelEu'
      ? 'Fuel EU Monitoring Plan in accordance with Regulation (EU) 2023/1805' : 'Monitoring Plan in accordance with the EU MRV Regulation 2015/757, as amended'}</p>
    <div class="kv3"><span class="k">IMO</span><span>${esc(ship.imo || plan.imo)}</span><span class="k">Name</span><span>${esc(name)}</span>
      <span class="k">Company</span><span>${esc(plan.companyName || '')}</span><span class="k">Ship type</span><span>${esc(ship.type || '')}</span>
      <span class="k">Flag</span><span>${esc(ship.flag || '')}</span><span class="k">Verifier</span><span>${esc(verifier || '')}</span></div>
    <div class="mb">Message board (Listing current active messages)</div>
    <h2>Monitoring plan particulars</h2>${kvHtml([['Creation date', plan.creationDate ? new Date(plan.creationDate).toLocaleDateString('en-GB') : ''],
      ['Monitoring plan status', status], ['Version', mpVersionLabel(plan)], ['', '']])}
    ${mpDocSections(plan, ship, mp)}${mpDocTables(plan, mp)}</div>`);
}
// H60: FuelEU planının adresi feu-mp (MRV planı mrv-mp); ikisi de aynı ekranı açar
const mpPath = (imo, plan, tab = 'mp-particulars') => `#private/myfleet/ship/${encodeURIComponent(imo)}/${plan?.regime === 'FuelEu' ? 'feu-mp' : 'mrv-mp'}/${plan.id || plan}/${tab}`;

async function shipPlans(imo) {
  const list = ((await api.monitoringPlans()).plans || []).filter(p => String(p.imo) === String(imo) && p.status !== 'GuncelligiYitirdi');
  const pick = regime => list.filter(p => p.regime === regime).sort((a, b) => b.version - a.version)[0] || null;
  return { Mrv: pick('Mrv'), FuelEu: pick('FuelEu') };
}

// Actions › MRV / FEU Monitoring Plan › Create | Edit
async function openRealPlan(s, regime = 'Mrv', mode = 'edit') {
  let plans;
  try { plans = await shipPlans(s._imo); } catch (e) { toast((e && e.message) || 'Could not load monitoring plans.'); return; }
  const existing = plans[regime];
  if (existing && mode !== 'create') { location.hash = mpPath(s._imo, existing); return; }
  if (CURRENT_ME?.workspace !== 'Sirket') { toast(`No ${MP_REGIME[regime].title} has been submitted for ${s.name || s._imo}.`); return; }
  if (existing) { toast(`A ${MP_REGIME[regime].title} already exists for ${s.name}.`); location.hash = mpPath(s._imo, existing); return; }
  const feu = regime === 'FuelEu';
  const w = modal(`Create ${MP_REGIME[regime].title}`, feu
    ? `<p class="mp-create-text">Please confirm the creation of the Fuel EU Monitoring Plan. If you wish to clone the sections of the MRV Monitoring Plan
       to the Fuel EU Monitoring Plan, check the following checkbox and click Confirm.</p>
       <label class="mp-create-clone"><input type="checkbox" id="mpClone"${plans.Mrv ? '' : ' disabled'}> Clone sections from MRV Monitoring Plan</label>
       ${plans.Mrv ? '' : '<p class="cfg-note">No MRV Monitoring Plan exists for this ship, so there is nothing to clone.</p>'}`
    : `<p class="mp-create-text">Please confirm the creation of the MRV Monitoring Plan for ship <b>${esc(s.name)}</b> (IMO ${esc(s.imo)}).</p>`,
    '<button type="button" class="btn" id="mpCreateYes">Confirm</button><button type="button" class="btn" id="mpCreateNo">Cancel</button>',
    { className: 'annual-fill-dialog' });
  $('#mpCreateNo', w.el).onclick = w.close;
  $('#mpCreateYes', w.el).onclick = async () => {
    const b = $('#mpCreateYes', w.el); b.disabled = true;
    try {
      const plan = await api.createPlan(s._imo, regime, undefined, Boolean($('#mpClone', w.el)?.checked));
      w.close(); toast(`${MP_REGIME[regime].title} created`);
      await loadRealShips(CURRENT_ME);
      location.hash = mpPath(s._imo, plan);
    } catch (e) { b.disabled = false; toast((e && e.message) || 'Could not create the monitoring plan.'); }
  };
}

/* MP › Ship sekmesi (Annex I Part B Table B.1): görünüm + "Ship" penceresi (Ship Particulars / Owner) + Update from ship data */
const MP_ICE_CLASSES = ['No Ice Class', 'IA Super', 'IA', 'IB', 'IC', 'ID'];
const MP_CLASS_SOCIETIES = ['ABS', 'BV', 'CCS', 'CRS', 'DNV', 'IRS', 'KR', 'LR', 'NK', 'PRS', 'RINA', 'RS', 'Türk Loydu'];
const MP_EFF_TYPES = ['EIV', 'EEDI', 'EEXI'];
const MP_PSC_TYPE = {
  'Bulk carrier': 'Bulk carrier', 'Chemical tanker': 'Chemical tanker', 'Combination carrier': 'Combination carrier',
  'Container ship': 'Container', 'Konteyner gemisi': 'Container', 'Container/ro-ro cargo ship': 'Ro-Ro cargo', 'Gas carrier': 'Gas carrier',
  'General cargo ship': 'General cargo/multipurpose', 'LNG carrier': 'Gas carrier', 'Oil tanker': 'Oil tanker', 'Other ship types': 'Other types',
  'Passenger ship': 'Passenger ship', 'Refrigerated cargo carrier': 'Refrigerated cargo', 'Ro-pax ship': 'Ro-Ro passenger ship',
  'Ro-ro ship': 'Ro-Ro cargo', 'Vehicle carrier': 'Vehicle carrier',
};
const mpEffText = sh => sh.effType && sh.effValue !== '' && sh.effValue != null ? `${sh.effType} (${sh.effValue} gCO₂/t·nm)` : (sh.eff || '');
function mpShipTabHtml(mp, editable, withUpdate = true) {
  const sh = mp.ship || {}, ow = mp.owner || {};
  const cell = (k, v, html) => `<span class="k">${esc(k)}</span><span class="v">${html ?? esc(v ?? '')}</span>`;
  return `<div class="mp-ship-grid">
      ${cell('IMO', sh.imo)}${cell('Name', sh.name)}${cell('Flag', '', flag(sh.flag))}
      ${cell('Ship Type', sh.type)}${cell('Gross Tonnage', sh.gt)}${cell('Port of registry', sh.registry)}
      ${cell('PSC Ship Type', sh.psc || MP_PSC_TYPE[sh.type] || '')}${cell('Deadweight', sh.dwt)}${cell('Home port', sh.home)}
      ${cell('Ice Class', sh.ice)}${cell('Classification Society', sh.classSoc)}${cell('Shipowner', ow.name || '-')}
      ${cell('Technical efficiency', mpEffText(sh))}<span></span><span></span><span></span><span></span>
      <span class="k wide">Other characteristics</span><span class="v wide">${esc(sh.other || '').replace(/\n/g, '<br>')}</span>
    </div>
    <div class="formbtns"><button class="btn" id="mpShipEdit"${editable ? '' : ' disabled'}>Edit</button>
      ${withUpdate ? `<button class="btn" id="mpShipUpdate"${editable ? '' : ' disabled'}>Update from ship data</button>` : ''}</div>`;
}
function openMpShipDialog(mp, onSave, opt = {}) {
  const sh = { ...(mp.ship || {}) }, ow = { ...(mp.owner || {}) };
  const opts = (list, v, blank) => `${blank ? '<option value=""></option>' : ''}${[...new Set([...(v && !list.includes(v) ? [v] : []), ...list])]
    .map(o => `<option${o === v ? ' selected' : ''}>${esc(o)}</option>`).join('')}`;
  const inp = (id, v, extra = '') => `<input id="${id}" value="${esc(v ?? '')}"${extra}>`;
  const lab = (id, t, req) => `<label class="k" for="${id}">${t}${req ? ' *' : ''}</label>`;
  const effType = sh.effType || (MP_EFF_TYPES.find(t => String(sh.eff || '').startsWith(t)) || '');
  const effValue = sh.effValue ?? (String(sh.eff || '').match(/[\d.]+/) || [''])[0];
  const w = modal('Ship', `<div class="mp-subtabs" role="tablist">
      <button type="button" class="active" data-st="p">Ship Particulars</button><button type="button" data-st="o">Owner</button></div>
    <form id="mpShipForm" class="mp-ship-form" novalidate>
      <div class="mp-ship-pane" data-pane="p">
        <span class="k">IMO Number</span><span class="v">${esc(sh.imo || '')}</span>
        ${lab('spFlag', 'Flag', true)}<select id="spFlag" required>${opts(CFG_COUNTRIES, sh.flag, true)}</select>
        ${lab('spName', 'Name', true)}${inp('spName', sh.name, ' required maxlength="100"')}
        ${lab('spReg', 'Port of registry')}${inp('spReg', sh.registry, ' maxlength="100"')}
        ${lab('spType', 'Ship type', true)}<select id="spType" required>${opts(SHIP_TYPES, sh.type, true)}</select>
        ${lab('spHome', 'Home port')}${inp('spHome', sh.home, ' maxlength="100"')}
        <span class="k">PSC Ship type</span><span class="v" id="spPsc">${esc(MP_PSC_TYPE[sh.type] || sh.psc || '')}</span>
        ${lab('spClass', 'Classification society')}<select id="spClass">${opts(MP_CLASS_SOCIETIES, sh.classSoc, true)}</select>
        ${lab('spGt', 'Gross Tonnage')}${inp('spGt', sh.gt, ' type="number" min="0" step="1"')}
        ${lab('spIce', 'Ice Class', true)}<select id="spIce" required>${opts(MP_ICE_CLASSES, sh.ice || 'No Ice Class')}</select>
        ${lab('spDwt', 'Deadweight')}<span class="unit">${inp('spDwt', sh.dwt, ' type="number" min="0" step="1"')} m tonnes</span>
        ${lab('spEffT', 'Technical Efficiency')}<span class="unit"><select id="spEffT">${opts(MP_EFF_TYPES, effType, true)}</select>
          ${inp('spEffV', effValue, ' type="number" min="0" step="0.01" aria-label="Technical efficiency value"')} gCO₂/t·nm</span>
        <label class="k wide" for="spOther">Other Characteristics</label><textarea id="spOther" class="wide" rows="3" maxlength="1000">${esc(sh.other || '')}</textarea>
      </div>
      <div class="mp-ship-pane" data-pane="o" hidden>${opt.shipPage ? `
        ${lab('owNumber', 'Number')}${inp('owNumber', ow.number, ' maxlength="20"')}
        ${lab('owName', 'Name', true)}${inp('owName', ow.name, ' maxlength="200"')}
        ${lab('owAddress', 'Address', true)}${inp('owAddress', ow.address, ' maxlength="200"')}
        ${lab('owCity', 'City')}${inp('owCity', ow.city, ' maxlength="100"')}
        ${lab('owCountry', 'Country')}<select id="owCountry">${opts(CFG_COUNTRIES, ow.country, true)}</select>
        ${lab('owPpb', 'Principal place Of business')}${inp('owPpb', ow.ppb, ' maxlength="100"')}` : `
        ${lab('owNumber', 'Number')}${inp('owNumber', ow.number, ' maxlength="20"')}
        ${lab('owName', 'Name')}${inp('owName', ow.name, ' maxlength="200"')}
        ${lab('owTax', 'Tax number')}${inp('owTax', ow.tax, ' maxlength="40"')}
        ${lab('owContact', 'Contact person')}${inp('owContact', ow.contact, ' maxlength="100"')}
        ${lab('owEmail', 'Email')}${inp('owEmail', ow.email, ' type="email" maxlength="100"')}
        ${lab('owPhone', 'Telephone')}${inp('owPhone', ow.phone, ' maxlength="40"')}
        ${lab('owAddress', 'Address')}${inp('owAddress', ow.address, ' maxlength="200"')}
        ${lab('owCity', 'City')}${inp('owCity', ow.city, ' maxlength="100"')}
        ${lab('owCountry', 'Country')}<select id="owCountry">${opts(CFG_COUNTRIES, ow.country, true)}</select>
        ${lab('owPpb', 'Principal place of business')}${inp('owPpb', ow.ppb, ' maxlength="100"')}`}
      </div>
      <p class="er-create-error" id="spErr" role="alert" hidden></p>
    </form>`,
    '<button type="submit" form="mpShipForm" class="btn" id="spSave">Save</button><button type="button" class="btn" id="spClose">Close</button>',
    { className: 'mp-ship-dialog' });
  const $w = sel => $(sel, w.el);
  $w('#spClose').onclick = w.close;
  w.el.querySelectorAll('[data-st]').forEach(b => b.onclick = () => {
    w.el.querySelectorAll('[data-st]').forEach(x => x.classList.toggle('active', x === b));
    w.el.querySelectorAll('[data-pane]').forEach(p => { p.hidden = p.dataset.pane !== b.dataset.st; });
  });
  $w('#spType').onchange = e => { $w('#spPsc').textContent = MP_PSC_TYPE[e.target.value] || ''; };
  // THETIS: "No Ice Class warning"
  $w('#spIce').onchange = e => {
    if (e.target.value !== 'No Ice Class') return;
    const iw = modal('No Ice Class warning', '<p class="as-nf-msg">Ships with no Ice Class assigned will not be able to discriminate distance traveled and time spent at sea through ice.</p>',
      '<button type="button" class="btn" id="iceWarnClose">Close</button>', { stacked: true, className: 'mp-xml-dialog as-report-dialog as-nf-dialog' });
    $('#iceWarnClose', iw.el).onclick = iw.close;
  };
  $w('#mpShipForm').onsubmit = async e => {
    e.preventDefault();
    const missing = [['#spName', 'Name'], ['#spType', 'Ship type'], ['#spFlag', 'Flag'], ['#spIce', 'Ice Class'],
      ...(opt.shipPage ? [['#owName', 'Owner name'], ['#owAddress', 'Owner address']] : [])].filter(([id]) => !$w(id).value.trim());
    const err = $w('#spErr');
    if (missing.length) {
      err.textContent = `Please fill in the mandatory fields: ${missing.map(([, l]) => l).join(', ')}.`; err.hidden = false;
      w.el.querySelector(`[data-st="${missing[0][0].startsWith('#ow') ? 'o' : 'p'}"]`).click(); $w(missing[0][0]).focus(); return;
    }
    const v = id => $w(id).value.trim();
    const next = {
      ship: { ...sh, name: v('#spName'), type: v('#spType'), psc: MP_PSC_TYPE[v('#spType')] || '', flag: v('#spFlag'), registry: v('#spReg'),
        home: v('#spHome'), classSoc: v('#spClass'), gt: v('#spGt'), dwt: v('#spDwt'), ice: v('#spIce'),
        effType: v('#spEffT'), effValue: v('#spEffV'), other: v('#spOther') },
      owner: { ...ow, number: v('#owNumber'), name: v('#owName'), address: v('#owAddress'), city: v('#owCity'), country: v('#owCountry'), ppb: v('#owPpb'),
        ...(opt.shipPage ? {} : { tax: v('#owTax'), contact: v('#owContact'), email: v('#owEmail'), phone: v('#owPhone') }) },
    };
    next.ship.eff = mpEffText(next.ship);
    const b = $w('#spSave'); b.disabled = true; err.hidden = true;
    try { await onSave(next); w.close(); }
    catch (ex) { b.disabled = false; err.textContent = (ex && ex.message) || 'Could not save.'; err.hidden = false; }
  };
  $w('#spName').focus();
}

async function renderRealMonitoringPlan(imo, planId, tab) {
  const view = $('#view');
  view.innerHTML = '<section class="detail"><p role="status">Loading monitoring plan…</p></section>';
  let plan;
  try { plan = await api.monitoringPlan(planId); }
  catch (e) { view.innerHTML = '<div class="placeholder">Monitoring plan not found.</div>'; return; }
  const R = MP_REGIME[plan.regime] || MP_REGIME.Mrv;
  const feu = plan.regime === 'FuelEu';
  const TABS = feu ? FEU_MP_TABS : MRV_MP_TABS;
  const ship = SHIPS.find(x => String(x._imo) === String(imo)) || { imo, _imo: imo, name: plan.shipName, type: '', flag: '', verifier: '', companyName: '' };
  const verifier = (ship._assignments || []).filter(a => a.regime === plan.regime).map(a => a.verifierName).join(', ')
    || plan.verifierName || (feu ? '' : ship.verifier || '');
  const mp = monitoringPlan({ ...ship, mpId: 'real-' + planId });   // varsayılanlar; kaydedilmiş bölümler sunucudan
  for (const [k, v] of Object.entries(plan.sections || {}))
    mp[k] = Array.isArray(v) ? JSON.parse(JSON.stringify(v)) : { ...(mp[k] || {}), ...v };
  if (!plan.sections?.ship && mp.ship) mp.ship.psc ||= MP_PSC_TYPE[mp.ship.type] || '';
  tab = TABS.some(([k]) => k === tab) ? tab : 'mp-particulars';
  const rerender = () => renderRealMonitoringPlan(imo, planId, tab);
  const triggers = new Set(plan.availableTriggers || []);
  // H32: boş MRV planı doğrulayıcıya gönderilemez (sunucu da reddeder)
  const mpEmpty = !feu && !(plan.sources || []).length;
  const isCompany = CURRENT_ME?.workspace === 'Sirket' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  const isVerifier = CURRENT_ME?.workspace === 'Dogrulayici' && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  const status = MP_STATUS_EN[plan.status] || plan.status;
  const events = (plan.events || []).filter(e => !e.rejected);
  const firstSubmit = events.find(e => e.trigger === 'DogrulayiciyaGonder');
  const assessed = events.filter(e => e.trigger === 'Degerlendir').pop();
  const fmtAt = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
  const can = trig => isCompany && triggers.has(trig);
  const canV = trig => isVerifier && triggers.has(trig);
  const docs = mpDocVersions(plan);
  const canGenerate = (isCompany || (isVerifier && plan.status !== 'Taslak')) && !['Silindi', 'GuncelligiYitirdi'].includes(plan.status);
  const revisionTable = () => `<div class="tablewrap mp-docv"><table class="grid mp-docv-grid">
      <thead><tr><th rowspan="2" class="nosort"></th><th rowspan="2">Date <span class="arrow">↓</span></th><th rowspan="2">Version</th><th rowspan="2">Status</th>
        <th colspan="3" class="grp">Generated by</th><th rowspan="2">Observations</th></tr>
        <tr><th>User</th><th>Entity</th><th>Entity name</th></tr></thead>
      <tbody>${docs.length ? docs.map((d, i) => ({ d, i })).reverse().map(({ d, i }) => `<tr>
        <td class="act"><button class="actbtn split" data-docv="${i}">Actions<i></i></button></td>
        <td>${esc(fmtDMY(d.at))}<br>${esc(new Date(d.at).toTimeString().slice(0, 5))}</td><td>${esc(d.version)}</td>
        <td>${esc(MP_STATUS_EN[d.status] || d.status)}</td><td>${esc(d.userName || '')}</td>
        <td>${esc(MP_ENTITY_EN[d.entityType] || d.entityType)}</td><td>${esc(d.entityName || '')}</td><td><div class="mp-obs" data-tip="${esc(d.observations || '')}">${esc(d.observations || '')}</div></td></tr>`).join('')
        : '<tr class="empty"><td colspan="8" class="none">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(1, 1, true)}<a class="exp" data-docv-export="pdf">PDF</a><a class="exp" data-docv-export="xls">XLS</a><a class="exp" data-docv-export="csv">CSV</a>
        <span class="right">${docs.length ? `Displaying 1 - ${docs.length} of ${docs.length}` : 'No data to display'}</span></div></div>
    <div class="formbtns"><button class="btn" id="mpGenDoc"${canGenerate ? '' : ' disabled'}>Generate MP document version</button></div>`;
  const historyTable = () => `<table class="grid cfg-grid mp-rev-grid"><thead><tr><th>Version</th><th>Date</th><th>Action</th><th>Status</th><th>Organisation</th><th>Note</th></tr></thead>
    <tbody>${events.length ? events.map((e, i) => ({ e, v: `${Math.max(0, plan.version - 1)}.${String(events.slice(0, i + 1).filter(x => x.trigger !== 'Olusturuldu' && x.from !== x.to).length).padStart(2, '0')}` }))
      .reverse().map(({ e, v }) => `<tr><td>${esc(v)}</td><td>${esc(fmtAt(e.at))}</td><td>${esc(MP_TRIG_EN[e.trigger] || e.trigger)}</td>
      <td>${esc(MP_STATUS_EN[e.to] || e.to)}</td><td>${esc(e.actorOrgName || e.actorOrgType)}</td><td>${esc(e.note || '')}</td></tr>`).join('')
      : '<tr><td colspan="6">No records found!</td></tr>'}</tbody></table>`;

  const tabBody = () => {
    switch (tab) {
      case 'mp-particulars':
        return `<div class="mp-part-grid">
            ${field('Creation date', fmtDMY(plan.creationDate || plan.createdAt))}${field(R.planStatus, status)}
            ${feu ? field('Version', mpVersionLabel(plan)) : ''}
          </div>
          <div class="formbtns"><button class="btn" id="mpPartEdit"${plan.canEditEquipment ? '' : ' disabled'}>Edit</button></div>`;
      case 'measuring-equipment':
        return planTableHtml(MRV_EQUIPMENT_TABLE, plan.equipment || [], plan.canEditEquipment) + mp.procedures.map((v, i) => procedureHtml(v, i, null, MP_PROC_ROWS)).join('');
      case 'emission-sources':
        return planTableHtml(MRV_SOURCES_TABLE, plan.sources || [], plan.canEditEquipment) + mpProcs(tab, mp);
      case 'fuel-consumers':
        return planTableHtml(fuelConsumersTable(), plan.sources || [], plan.canEditEquipment) + mpProcs(tab, mp);
      case 'substitute':
        return mpGrid(SUB_COLS, (mp.substitute || []).map((r, i) => ({ ...r, no: String(i + 1) })), 'sub-real')
          + `<div class="formbtns"><button class="btn" id="mpAddSubstitute"${plan.canEditEquipment ? '' : ' disabled'}>Add substitute source of energy</button></div>` + mpProcs(tab, mp);
      case 'ccs-ccu':
        return '<p class="mp-note">On-board CO₂ capture (CCS), utilisation (CCU) units and the fate of the captured CO₂ are declared here, in accordance with the EU MRV Regulation.</p>'
          + mpGrid(CCS_COLS, (mp.ccs || []).map((r, i) => ({ ...r, no: String(i + 1) })), 'ccs-real')
          + `<div class="formbtns"><button class="btn" id="mpAddCcs"${plan.canEditEquipment ? '' : ' disabled'}>Add CCS/CCU unit</button></div>`;
      case 'navigation': case 'cargo':
        return mpSubTabsHtml(tab, mp);
      case 'control-activities': case 'further-info':
        return mpProcs(tab, mp);
      case 'docs':
        return `<table class="grid cfg-grid"><thead><tr><th>Document</th><th>Upload date</th><th>Uploaded by</th></tr></thead>
          <tbody>${(mp.docs || []).length ? mp.docs.map((d, i) => `<tr><td>${d.data ? `<a href="#" data-mp-doc="${i}">${esc(d.name)}</a>` : esc(d.name)}</td>
            <td>${esc(fmtDMY(d.at))}</td><td>${esc(d.by)}</td></tr>`).join('')
            : '<tr><td colspan="3">No records found!</td></tr>'}</tbody></table>
          ${isCompany ? '<div class="formbtns"><button class="btn" id="mpUpDoc">Upload document</button><input type="file" id="mpDocFile" hidden></div>' : ''}`;
      case 'assessment':
        return `<div class="summary mp mp-part">
            ${field('Assessment status', plan.status === 'Degerlendirildi' ? 'Assessed' : plan.status === 'Eskidi' ? 'Outdated' : 'Not assessed')}
            ${field('Date of assessment', assessed ? fmtDMY(assessed.at) : '')}
            ${field('Verifier', assessed?.actorOrgName || verifier)}${field('Assessment valid until', assessed ? fmtDMY(new Date(new Date(assessed.at).getTime() + 365 * 864e5).toISOString()) : '')}
            ${field('Verifier comments', assessed?.note || '')}
          </div>`;
      case 'fuel-tanks':
        return mpGrid(MP_TANK_COLS, (mp.tanks || []).map(mpTankRow), 'tanks').replace('class="grid rtable cols lines"', 'class="grid rtable cols lines mp-ft-grid mp-tank-grid"')
          + `<div class="formbtns"><button class="btn" id="mpAddTank"${plan.canEditEquipment ? '' : ' disabled'}>Add fuel tank</button></div>`;
      case 'fuel-consumption': {
        // THETIS: Fuel consumption / Differentiated criteria / Data Gaps alt sekmeleri, her biri prosedür blokları
        const sub = state.mpSub || 'consumption';
        const subs = [['consumption', 'Fuel consumption'], ['differentiated', 'Differentiated criteria'], ['gaps', 'Data Gaps']];
        const blocks = {
          consumption: [['fcProcedure', 'Procedures for determining fuel bunkered and fuel in tanks'],
            ['fcCross', 'Regular cross-checks between bunkering quantity as provided by BDN and bunkering quantity indicated by on-board measurement']],
          differentiated: [['fcDiff', 'Method used to determine fuel consumption for each differentiated reporting criterion']],
          gaps: [['fcGaps', 'Method to be used to estimate fuel consumption in case of data gaps']],
        };
        return `<div class="subtabs mp-subnav">${subs.map(([k, l]) => `<button data-sub="${k}"${k === sub ? ' class="active"' : ''}>${l}</button>`).join('')}</div>`
          + blocks[sub].map(([k, t]) => { mp[k] ||= emptyProc(); return procBlock(t, mp[k], k, MP_PROC_ROWS); }).join('');
      }
      case 'fuel-types':
        return mpGrid(MP_FUEL_EF_COLS, (mp.fuelTypes || []).map(r => ({ ...r, type: mpFuelTypeName(r) })), 'fuelTypes').replace('class="grid rtable cols lines"', 'class="grid rtable cols lines mp-ft-grid"')
          + `<div class="formbtns"><button class="btn" id="mpAddFuel"${plan.canEditEquipment ? '' : ' disabled'}>Add fuel type</button></div>`;
      case 'mp-revision':
        return revisionTable();
      case 'ship':
        return mpShipTabHtml(mp, plan.canEditEquipment);
      default:
        return mpTabHtml(tab, mp);
    }
  };

  // THETIS mesaj panosu: karşı tarafın son durum değişikliği "Info! Ship X MP <durum>" (× ile kapanır)
  const lastEv = events.filter(e => e.trigger !== 'Olusturuldu' && e.from !== e.to).pop();
  const myType = CURRENT_ME?.workspace;
  const infoKey = lastEv ? `mpInfo:${planId}:${lastEv.at}` : '';
  let infoSeen = false;
  try { infoSeen = !!infoKey && localStorage.getItem(infoKey) === '1'; } catch (e) { /* depolama yok */ }
  const infoBand = lastEv && lastEv.to === plan.status && lastEv.actorOrgType !== myType && !infoSeen
    ? `<div class="cfg-band info cfg-band-x mp-info-band"><b>ℹ Info!</b> Ship ${esc(ship.name || plan.shipName)} ${feu ? 'Fuel EU ' : ''}Monitoring Plan ${esc(MP_STATUS_EN[lastEv.to] || lastEv.to)}<button type="button" class="cfg-band-close" id="mpInfoX" aria-label="Close">×</button></div>` : '';

  const seenMsg = text => { try { return localStorage.getItem(`mpMsg:${planId}:${text}`) === '1'; } catch (e) { return false; } };
  const contentBands = mpContentMessages(mp, plan.sources, ship).filter(([lvl, text]) => lvl === 'err' || !seenMsg(text)).map(([lvl, text]) =>
    `<div class="cfg-band ${lvl} mp-msg-band${lvl === 'warn' ? ' cfg-band-x' : ''}"><b>${lvl === 'err' ? '⊘ Error!' : '⚠ Warning!'}</b> ${esc(text)}${
      lvl === 'warn' ? `<button type="button" class="cfg-band-close" data-msg-x="${esc(text)}" aria-label="Close">×</button>` : ''}</div>`).join('');
  view.innerHTML = `
  ${infoBand}${contentBands}${preparerBand()}
  <section class="detail">
    <div class="bar">
      <button class="btn" id="toFleet">MyFleet</button>
      <button class="btn" id="toShip">Ship</button>
      <button class="btn dark split" id="mpMenu">Monitoring Plan<i></i></button>
      <button class="btn split" id="reportsMenu">Emission Report<i></i></button>
      <span class="right">${feu ? '' : '<button class="btn" id="mpPrint">Print to PDF</button>'}
        <button class="btn" id="mpHistory">Data history</button>${isVerifier ? `
        <button class="btn" id="mpReqRevision"${canV('RevizyonIste') ? '' : ' disabled'}>Submit to Company</button>
        <button class="btn" id="mpAssess"${canV('Degerlendir') ? '' : ' disabled'}>Assessed</button>` : `
        <button class="btn" id="mpSubmit"${can('DogrulayiciyaGonder') && !mpEmpty ? '' : ' disabled'}${can('DogrulayiciyaGonder') && mpEmpty ? ' title="Add at least one emission source before submitting."' : ''}>Submit to Verifier</button>
        ${feu ? '' : `<button class="btn" id="mpSubmitAuthority"${can('IdareyeSun') ? '' : ' disabled'}>Submit to Admin Authority</button>`}
        <button class="btn" id="mpRevise"${can('RevizyonaAl') ? '' : ' disabled'}>Revise plan</button>
        <button class="btn" id="mpRevalidate"${can('YenidenDogrula') ? '' : ' disabled'}>Revalidate</button>
        <button class="btn" id="mpClone"${isCompany && !['Silindi', 'GuncelligiYitirdi'].includes(plan.status) ? '' : ' disabled'}>Clone</button>
        <button class="btn" id="mpDelete"${can('Sil') ? '' : ' disabled'}>Delete</button>`}
      </span>
    </div>
    <div class="summary mp">
      ${field('IMO', ship.imo)}${field('Name', ship.name || plan.shipName)}${field(R.company, plan.companyName || ship.companyName || '')}${field(R.status, status)}
      ${field('Ship type', ship.type)}${fieldHtml('Flag', flag(ship.flag))}${field(R.verifier, verifier)}
    </div>
    <div class="tabs mp-tabs">${TABS.map(([k, l]) => `<button data-tab="${k}"${k === tab ? ' class="active"' : ''}>${l}</button>`).join('')}</div>
    <div id="tabBody" class="mp-thetis">${tabBody()}</div>
  </section>`;

  // H43: idare / bayrak devleti şirketin filo ekranına değil kendi ana ekranına döner
  const ownHome = ['authority', 'flagstate'].includes(state.role) ? ROLES[state.role].home : null;
  $('#toFleet').onclick = () => { location.hash = ownHome || '#private/myfleet'; };
  $('#toShip').onclick = () => { if (ownHome) location.hash = ownHome; else if (isVerifier) location.hash = '#private/myfleet'; else location.hash = `#private/myfleet/ship/${encodeURIComponent(imo)}/edit/ship`; };
  $('#mpMenu').onclick = e => {
    e.stopPropagation();
    popup(e.currentTarget, '<div class="item" data-go="Mrv">MRV Monitoring Plan</div><div class="item" data-go="FuelEu">FEU Monitoring Plan</div>',
      go => { if (go !== plan.regime) openRealPlan(isVerifier ? { ...ship, _imo: imo } : ship, go); });
  };
  $('#reportsMenu').onclick = e => { e.stopPropagation(); openShipEmissionReportMenu(e.currentTarget, String(imo)); };
  view.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => { location.hash = mpPath(imo, plan, b.dataset.tab); });
  $('#mpHistory').onclick = () => {
    const w = modal(`Data history — ${R.title}`, historyTable(), '<button type="button" class="btn" id="mpHistClose">Close</button>', { className: 'cfg-dialog' });
    $('#mpHistClose', w.el).onclick = w.close;
  };

  view.querySelectorAll('[data-msg-x]').forEach(b => b.onclick = () => {
    try { localStorage.setItem(`mpMsg:${planId}:${b.dataset.msgX}`, '1'); } catch (e) { /* depolama yok */ }
    b.parentElement.remove();
  });
  $('#mpInfoX')?.addEventListener('click', e => {
    try { localStorage.setItem(infoKey, '1'); } catch (err) { /* depolama yok */ }
    e.currentTarget.parentElement.remove();
  });
  // Durum geçişleri → THETIS onay penceresi ("Generate MP document version" kutusu) → sunucudaki durum makinesi
  const MPN = feu ? 'Fuel EU Monitoring Plan' : 'Monitoring Plan';
  // genCheck: THETIS "Assessed" penceresinde yeni sürüm üretimi önerilir (kutu işaretli gelir)
  const transition = (ep, title, text, after, withVersion = true, genCheck = false, reason = null) => {
    const w = modal(title, `<div class="mp-tr-body"><p>${text}</p>${reason ? `<label for="mpTrNote"><b>${reason.label}${reason.required ? ' *' : ''}</b></label>
      <textarea id="mpTrNote" rows="4" maxlength="1500" style="width:100%;box-sizing:border-box"></textarea>` : ''}${withVersion
      ? `<p>Please indicate if a new document version should be generated and confirm the status change.</p><label class="mp-tr-chk"><input type="checkbox" id="mpTrGen"${genCheck ? ' checked' : ''}> Generate MP document version</label>` : ''}
      <p class="er-create-error" id="mpTrErr" role="alert" hidden></p></div>`,
      '<button type="button" class="btn" id="mpTrYes">Confirm</button><button type="button" class="btn" id="mpTrNo">Cancel</button>',
      { className: 'mp-src-dialog' });
    $('#mpTrNo', w.el).onclick = w.close;
    $('#mpTrYes', w.el).onclick = async () => {
      const b = $('#mpTrYes', w.el), err = $('#mpTrErr', w.el);
      const note = ($('#mpTrNote', w.el)?.value || '').trim();
      if (reason?.required && !note) { err.textContent = `Please fill in: ${reason.label}.`; err.hidden = false; return; }
      b.disabled = true; err.hidden = true;
      try { await api.planAction(planId, ep, note || undefined, !!$('#mpTrGen', w.el)?.checked); w.close(); await loadRealShips(CURRENT_ME); (after || rerender)(); }
      catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'The action could not be completed.'; err.hidden = false; }
    };
  };
  $('#mpSubmit')?.addEventListener('click', () => { if (can('DogrulayiciyaGonder')) transition('submit', 'Submit to Verifier',
    `${MPN} status will be changed to <b>Submitted to Verifier</b>.</p>
     <p>Company will not be able to amend its ${MPN} content while the plan is submitted to the verifier.`); });
  $('#mpAssess')?.addEventListener('click', () => { if (canV('Degerlendir')) transition('assess', 'Assessed',
    `${MPN} status will be changed to <b>Assessed</b>.</p>
     <p>You will not be able to amend the ${MPN} while the plan is Assessed.`, undefined, true, true, { label: 'Comments for the company', required: false }); });
  $('#mpReqRevision')?.addEventListener('click', () => { if (canV('RevizyonIste')) transition('request-revision', 'Submit to Company',
    `${MPN} status will be changed to <b>Under Revision</b>.</p>
     <p>Company will be able to amend its ${MPN} content and submit it to the verifier again.`, undefined, true, false, { label: 'Reason (sent to the company)', required: true }); });
  $('#mpRevise')?.addEventListener('click', () => { if (can('RevizyonaAl')) transition('revise', 'Revise plan',
    `${MPN} status will be changed to <b>Under Revision</b>.</p>
     <p>After the amendments the plan must be submitted to the verifier again for assessment.`); });
  // H42: değerlendirilmiş plan idareye normal arayüzden sunulur (gizli #private/mplans sayfası gerekmez)
  $('#mpSubmitAuthority')?.addEventListener('click', () => { if (can('IdareyeSun')) transition('submit-to-authority', 'Submit to Admin Authority',
    `${MPN} status will be changed to <b>Submitted to Administering Authority</b>.</p>
     <p>The Administering Authority will be able to view the assessed plan.`); });
  $('#mpRevalidate')?.addEventListener('click', () => { if (can('YenidenDogrula')) transition('revalidate', 'Revalidate',
    `Company acknowledges no changes in the ${MPN}: status will be changed back to <b>Assessed</b>.`); });
  $('#mpDelete')?.addEventListener('click', () => { if (can('Sil')) transition('delete', 'Delete',
    `The ${MPN} of ${esc(ship.name || plan.shipName)} will be deleted. Do you want to continue?`, () => { location.hash = '#private/myfleet'; }, false); });
  // Clone: THETIS 3 adımlı pencere (güncel plan)
  $('#mpClone')?.addEventListener('click', () => openMpCloneDialog({ planId, regime: plan.regime, imo, after: rerender }));
  // MP revision: belge sürümleri
  $('#mpPrint')?.addEventListener('click', () => printMpAllTabs(plan, ship, R, verifier, mp));
  // Generate MP document version / Edit: THETIS penceresi (Date, Version, Status, User, Entity, Entity name, Observations)
  const docVersionDialog = (doc) => {
    const nextNo = docs.length ? Math.max(...docs.map(d => d.number)) + 1 : 1;
    const vals = doc ? [fmtAt(doc.at), doc.version, MP_STATUS_EN[doc.status] || doc.status, doc.userName || '', MP_ENTITY_EN[doc.entityType] || doc.entityType, doc.entityName || '']
      : [fmtAt(new Date().toISOString()), `${plan.version || 1}.${String(nextNo).padStart(2, '0')}`, status, CURRENT_ME?.userName || '',
        isVerifier ? 'Verifier' : 'Company', CURRENT_ME?.organizationName || ''];
    const labels = ['Date', 'Version', 'Status', 'User', 'Entity', 'Entity name'];
    const w = modal(doc ? 'Edit MP document version' : 'Generate MP document version', `<div class="mp-docv-form">
        ${labels.map((l, i) => `<span class="k">${l}</span><span class="v">${esc(vals[i])}</span>`).join('')}
        <label class="k" for="mpGenNote">Observations</label><textarea id="mpGenNote" rows="3" maxlength="1000">${esc(doc?.observations || '')}</textarea>
        <p class="er-create-error" id="mpGenErr" role="alert" hidden></p></div>`,
      '<button type="button" class="btn" id="mpGenYes">Save</button><button type="button" class="btn" id="mpGenNo">Close</button>',
      { className: 'annual-fill-dialog' });
    $('#mpGenNo', w.el).onclick = w.close;
    $('#mpGenNote', w.el).focus();
    $('#mpGenYes', w.el).onclick = async () => {
      const b = $('#mpGenYes', w.el); b.disabled = true;
      const obs = $('#mpGenNote', w.el).value.trim() || undefined;
      try {
        if (doc) await api.editMpDocVersion(planId, doc.id, obs); else await api.generateMpDocVersion(planId, obs);
        w.close(); toast(doc ? 'MP document version saved' : 'MP document version generated'); rerender();
      } catch (e) { b.disabled = false; const err = $('#mpGenErr', w.el); err.textContent = (e && e.message) || 'Could not save the document version.'; err.hidden = false; }
    };
  };
  $('#mpGenDoc')?.addEventListener('click', () => docVersionDialog(null));
  view.querySelectorAll('[data-docv]').forEach(btn => btn.onclick = e => {
    e.stopPropagation();
    const doc = docs[Number(btn.dataset.docv)];
    const editable = doc.canEdit && (isCompany || isVerifier);
    popup(btn, `<div class="item" data-go="download">Download</div>
      <div class="item${editable ? '' : ' disabled'}" data-go="edit">Edit</div><div class="item${editable ? '' : ' disabled'}" data-go="delete">Delete</div>
      ${isCompany ? `<div class="item${doc.hasContent ? '' : ' disabled'}" data-go="clone">Clone</div>` : ''}`, go => {
      if (go === 'download') return openMpDocument(plan, ship, R, doc, verifier, mp);
      if (go === 'clone') return doc.hasContent && openMpCloneDialog({ planId, regime: plan.regime, imo, versionId: doc.id, after: rerender });
      if (!editable) return;
      if (go === 'edit') return docVersionDialog(doc);
      const w = modal('Delete', `<div class="mp-confirm"><p>MP document version <b>${esc(doc.version)}</b> will be deleted. Do you want to continue?</p></div>`,
        '<button type="button" class="btn" id="mpDvYes">Confirm</button><button type="button" class="btn" id="mpDvNo">Cancel</button>', { className: 'annual-fill-dialog' });
      $('#mpDvNo', w.el).onclick = w.close;
      $('#mpDvYes', w.el).onclick = async () => {
        try { await api.deleteMpDocVersion(planId, doc.id); w.close(); toast('MP document version deleted'); rerender(); }
        catch (err) { toast((err && err.message) || 'Could not delete the document version.'); }
      };
    });
  });
  view.querySelectorAll('[data-docv-export]').forEach(a => a.onclick = () => {
    const rows = [['Date', 'Version', 'Status', 'User', 'Entity', 'Entity name', 'Observations'],
      ...docs.slice().reverse().map(d => [fmtAt(d.at), d.version, MP_STATUS_EN[d.status] || d.status, d.userName || '', MP_ENTITY_EN[d.entityType] || d.entityType, d.entityName || '', d.observations || ''])];
    // H75: PDF yazdırır, XLS Excel dosyası, CSV metin dosyası indirir (hepsi CSV değil)
    const type = a.dataset.docvExport;
    const cols = rows[0].map((label, k) => ({ key: String(k), label }));
    if (type === 'pdf') { exportPdf(cols, rows.slice(1).map(r => Object.fromEntries(r.map((v, k) => [String(k), v]))), `mp-revision-${imo}.pdf`, `MP revision — IMO ${imo}`); return; }
    const data = rows.slice(1).map(r => Object.fromEntries(r.map((v, k) => [String(k), v])));
    if (type === 'xls') exportXls(cols, data, `mp-revision-${imo}.xls`);
    else exportCsv(cols, data, `mp-revision-${imo}.csv`);
  });

  if (tab === 'mp-particulars') $('#mpPartEdit')?.addEventListener('click', () => {
    const w = modal('Monitoring Plan particulars', `<div class="mp-docv-form">
        <label class="k" for="mpCreDate">Creation date *</label><input type="date" id="mpCreDate" required max="${todayISO()}"
          value="${esc(localDay(plan.creationDate || plan.createdAt))}">
        <span class="k">${esc(R.planStatus)}</span><span class="v">${esc(status)}</span>
        <p class="er-create-error" id="mpCreErr" role="alert" hidden></p></div>`,
      '<button type="button" class="btn" id="mpCreYes">Save</button><button type="button" class="btn" id="mpCreNo">Cancel</button>',
      { className: 'annual-fill-dialog' });
    $('#mpCreNo', w.el).onclick = w.close;
    $('#mpCreYes', w.el).onclick = async () => {
      const input = $('#mpCreDate', w.el), err = $('#mpCreErr', w.el);
      if (!input.value) { input.setCustomValidity(i18n('Enter the creation date.')); input.reportValidity(); return; }
      const b = $('#mpCreYes', w.el); b.disabled = true;
      try { await api.setPlanParticulars(planId, input.value); w.close(); toast('Saved.'); rerender(); }
      catch (e) { b.disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
    };
  });
  if (['measuring-equipment', 'emission-sources', 'fuel-consumers'].includes(tab)) {
    const eq = tab === 'measuring-equipment';
    const src = tab === 'emission-sources';
    const table = eq ? MRV_EQUIPMENT_TABLE : tab === 'fuel-consumers' ? fuelConsumersTable() : MRV_SOURCES_TABLE;
    const rows = (eq ? plan.equipment : plan.sources) || [];
    if (!plan.canEditEquipment) {
      const tbody = $('.er-equipment tbody', view);
      if (tbody) tbody.onclick = e => {
        const btn = e.target.closest('[data-monitoring-row]'); if (!btn) return;
        e.stopPropagation();
        const row = rows[Number(btn.dataset.monitoringRow)];
        popup(btn, '<div class="item" data-go="view">View</div>', () => src ? openMpSourceDialog(row, plan.equipment || [], null, true)
          : eq ? openMpEquipmentDialog(row, null, true) : viewMonitoringRow(table, row));
      };
    } else bindMonitoringTable($('.er-equipment', view), table, rows, {
      form: src ? (saveFn, done, item) => openMpSourceDialog(item, plan.equipment || [], async v => done(await saveFn(v)))
        : eq ? (saveFn, done, item) => openMpEquipmentDialog(item, async v => done(await saveFn(v))) : undefined,
      add: value => eq ? api.addPlanEquipment(planId, value) : api.addPlanEmissionSource(planId, value),
      edit: (rowId, value) => eq ? api.updatePlanEquipment(planId, rowId, value) : api.updatePlanEmissionSource(planId, rowId, value),
      remove: rowId => eq ? api.deletePlanEquipment(planId, rowId) : api.deletePlanEmissionSource(planId, rowId),
      apply: result => {
        // kaynak eklenince/silinince üstteki hata/uyarı bantları (ör. yakıt türleri uyumsuz) güncel kalsın
        const before = JSON.stringify(mpContentMessages(mp, plan.sources, ship));
        if (eq) plan.equipment = result.items; else plan.sources = result.items;
        if (JSON.stringify(mpContentMessages(mp, plan.sources, ship)) !== before) setTimeout(rerender);
        return result.items;
      },
    });
  }
  if (tab === 'fuel-tanks') {
    const rowsTk = () => mp.tanks || [];
    const saveTk = async next => { await api.savePlanSection(planId, 'tanks', next); mp.tanks = next; rerender(); };
    const nextNo = () => String(rowsTk().reduce((m, t) => Math.max(m, Number(t.number) || 0), 0) + 1);
    $('#mpAddTank').onclick = () => openMpTankDialog(null, plan.equipment || [], v => saveTk([...rowsTk(), { ...v, number: nextNo() }]));
    view.querySelectorAll('[data-grid="tanks"]').forEach(btn => btn.onclick = e => {
      e.stopPropagation();
      const i = Number(btn.dataset.i), row = rowsTk()[i];
      const menu = plan.canEditEquipment ? '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>'
        : '<div class="item" data-go="view">View</div>';
      popup(btn, menu, async action => {
        if (action === 'view') return openMpTankDialog(row, plan.equipment || [], null, true);
        if (action === 'edit') return openMpTankDialog(row, plan.equipment || [], v => saveTk(rowsTk().map((r, j) => j === i ? { ...v, number: r.number } : r)));
        if (!window.confirm('Delete this fuel tank?')) return;
        try { await saveTk(rowsTk().filter((_, j) => j !== i)); } catch (err) { toast((err && err.message) || 'Could not delete.'); }
      });
    });
  }
  if (tab === 'fuel-types') {
    const rowsFt = () => mp.fuelTypes || [];
    const saveFt = async next => { await api.savePlanSection(planId, 'fuelTypes', next); mp.fuelTypes = next; rerender(); };
    $('#mpAddFuel').onclick = () => openMpFuelTypeDialog(null, rowsFt(), v => saveFt([...rowsFt(), v]));
    view.querySelectorAll('[data-grid="fuelTypes"]').forEach(btn => btn.onclick = e => {
      e.stopPropagation();
      const i = Number(btn.dataset.i), row = rowsFt()[i];
      const menu = plan.canEditEquipment ? '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>'
        : '<div class="item" data-go="view">View</div>';
      popup(btn, menu, async action => {
        if (action === 'view') return openMpFuelTypeDialog(row, [], null, true);
        if (action === 'edit') return openMpFuelTypeDialog(row, rowsFt().filter((_, j) => j !== i), v => saveFt(rowsFt().map((r, j) => j === i ? v : r)));
        if (!window.confirm('Delete this fuel type?')) return;
        try { await saveFt(rowsFt().filter((_, j) => j !== i)); } catch (err) { toast((err && err.message) || 'Could not delete.'); }
      });
    });
  }
  // CCS / CCU birimleri ve ikame enerji kaynakları: ekle / düzenle / sil (plan bölümü sunucuda)
  const listEditor = (key, fields, title) => ({
    add: () => openMpRowDialog(`Add ${title}`, fields, {}, async v => { mp[key] = [...(mp[key] || []), v]; await saveSections([key]); }),
    row: (btn, i) => {
      const can = plan.canEditEquipment && isCompany, row = (mp[key] || [])[i];
      popup(btn, can ? '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>' : '<div class="item" data-go="view">View</div>', async go => {
        if (go === 'view') return openMpRowDialog(title, fields, row, null);
        if (go === 'edit') return openMpRowDialog(`Edit ${title}`, fields, row, async v => { mp[key] = mp[key].map((r, j) => j === i ? v : r); await saveSections([key]); });
        if (!window.confirm(`Delete this ${title}?`)) return;
        mp[key] = mp[key].filter((_, j) => j !== i); trySave([key]);
      });
    },
  });
  const ccsEd = listEditor('ccs', CCS_FIELDS, 'CCS/CCU unit'), subEd = listEditor('substitute', SUB_FIELDS, 'substitute source of energy');
  $('#mpAddCcs')?.addEventListener('click', ccsEd.add);
  $('#mpAddSubstitute')?.addEventListener('click', subEd.add);
  view.querySelectorAll('[data-grid="ccs-real"], [data-grid="sub-real"]').forEach(b => b.onclick = e => {
    e.stopPropagation(); (b.dataset.grid === 'ccs-real' ? ccsEd : subEd).row(b, +b.dataset.i);
  });
  if (!plan.canEditEquipment) view.querySelectorAll('#tabBody [data-proc-edit], #tabBody [data-gproc-edit], #mpEdit, #mpPartEdit, #mpAddSubstitute')
    .forEach(b => { b.disabled = true; });
  if (CURRENT_ME?.workspace !== 'Sirket') {
    const body = $('#tabBody');
    body.querySelectorAll('.formbtns, .er-equipment-actions').forEach(x => { if (!x.querySelector('#mpGenDoc')) x.remove(); });
    body.querySelectorAll('.er-equipment-row-actions').forEach(x => x.remove());
    body.querySelectorAll('table.rtable:not(.mp-docv-grid)').forEach(t => {
      t.querySelector('col.c-act')?.remove();
      t.querySelectorAll('tr').forEach(tr => { const c = tr.firstElementChild; if (c && (c.classList.contains('act') || (c.tagName === 'TH' && !c.textContent.trim()))) c.remove(); });
      t.querySelectorAll('td.none[colspan]').forEach(td => { td.colSpan = Math.max(1, td.colSpan - 1); });
    });
  }
  if (tab === 'docs') {
    // belge sunucuda (plan bölümü "docs") saklanır; listeden indirilir
    view.querySelectorAll('[data-mp-doc]').forEach(a => a.onclick = e => {
      e.preventDefault();
      const d = mp.docs[+a.dataset.mpDoc];
      const l = document.createElement('a'); l.href = d.data; l.download = d.name; l.click();
    });
    if ($('#mpUpDoc')) {
      $('#mpUpDoc').onclick = () => $('#mpDocFile').click();
      $('#mpDocFile').onchange = e => {
        const f = e.target.files[0]; if (!f) return;
        if (f.size > 35000) { toast('The document is too large (maximum 35 KB).'); return; }
        const rd = new FileReader();
        rd.onload = () => {
          mp.docs = [...(mp.docs || []), { name: f.name, at: new Date().toISOString(), by: CURRENT_ME?.fullName || CURRENT_ME?.userName || '', data: rd.result }];
          trySave(['docs']);
        };
        rd.readAsDataURL(f);
      };
    }
  }
  // Diğer bölümler (Ship, Company, prosedürler…): Edit / Save / Cancel — prototip ile aynı davranış
  $('#mpEdit')?.addEventListener('click', () => { state.mpEdit = tab; rerender(); });
  view.querySelectorAll('[data-proc-edit]').forEach(b => b.onclick = () => {
    const i = Number(b.dataset.procEdit);
    openMpProcDialog(MP_PROC_ROWS, mp.procedures[i] || emptyProc(), async next => { mp.procedures[i] = next; await saveSections(['procedures']); });
  });
  view.querySelectorAll('[data-mp-cancel]').forEach(b => b.onclick = () => { state.mpEdit = null; rerender(); });
  // Bölüm kaydı sunucuya (yalnız Draft / Under Revision)
  const saveSections = async (keys, msg = 'Saved.') => {
    for (const k of keys) await api.savePlanSection(planId, k, mp[k]);
    state.mpEdit = null; toast(msg); rerender();
  };
  const trySave = keys => saveSections(keys).catch(e => toast((e && e.message) || 'Could not save.'));
  $('#mpSave')?.addEventListener('click', () => {
    const keys = new Set();
    view.querySelectorAll('#tabBody input[data-o]').forEach(i => { mp[i.dataset.o][i.dataset.k] = i.value.trim(); keys.add(i.dataset.o); });
    trySave([...keys]);
  });
  view.querySelectorAll('[data-proc-save]').forEach(b => b.onclick = () => {
    view.querySelectorAll(`textarea[data-proc="${b.dataset.procSave}"]`).forEach(t => { mp.procedures[t.dataset.proc][t.dataset.j] = t.value.trim(); });
    trySave(['procedures']);
  });
  view.querySelectorAll('[data-gproc-edit]').forEach(b => b.onclick = () => {
    const key = b.dataset.gprocEdit;
    const rows = MP_BLOCKS[key]?.[1] || MP_PROC_ROWS;
    openMpProcDialog(rows, MP_BLOCKS[key] ? mpBlockValues(mp, key) : mp[key] || emptyProc(), async next => { mp[key] = next; await saveSections([key]); });
  });
  view.querySelectorAll('[data-gproc-save]').forEach(b => b.onclick = () => {
    const key = b.dataset.gprocSave;
    view.querySelectorAll(`textarea[data-gproc="${key}"]`).forEach(t => { mp[key][t.dataset.j] = t.value.trim(); });
    trySave([key]);
  });
  // Ship sekmesi: Edit (pencere) + Update from ship data (onay)
  $('#mpShipEdit')?.addEventListener('click', () => openMpShipDialog(mp, async next => {
    mp.ship = next.ship; mp.owner = next.owner; await saveSections(['ship', 'owner']);
  }));
  $('#mpShipUpdate')?.addEventListener('click', () => {
    const w = modal('Confirm ship data update', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
      <p>Ship information will be overwritten. Please confirm</p></div>`,
      '<button type="button" class="btn" id="spUpYes">Confirm</button><button type="button" class="btn" id="spUpNo">Cancel</button>',
      { className: 'annual-fill-dialog' });
    $('#spUpNo', w.el).onclick = w.close;
    $('#spUpYes', w.el).onclick = async () => {
      const b = $('#spUpYes', w.el); b.disabled = true;
      const p = shipParticulars(ship);
      mp.ship = { ...p.ship, imo: ship.imo || mp.ship?.imo, psc: MP_PSC_TYPE[p.ship.type] || p.ship.psc || '' };
      mp.owner = { ...p.owner };
      try { await saveSections(['ship', 'owner'], 'Ship data updated.'); w.close(); }
      catch (e) { b.disabled = false; toast((e && e.message) || 'Could not update.'); }
    };
  });
  view.querySelectorAll('[data-sub]').forEach(b => b.onclick = () => { state.mpSub = b.dataset.sub; state.mpEdit = null; rerender(); });
}

/* ===================== Public (pre-login) pages ===================== */
const PUBLIC_TABS = [['eumrv', 'MRV-TR'], ['emission-report', 'GHG Emission Report'], ['register', 'Register'], ['faq', 'FAQ']];
// The real Login button hands off to EU Login (the European Commission's sign-in);
// here it just enters the demo, so no credentials are asked for or collected.
const enterApp = () => { location.hash = '#private/mycompanies'; };

function publicLanding() {
  // A1c / A1d / A1e: bağlantılar gerçek hedeflerine gider (yönetmelik metni EUR-Lex'te, SSS sekmesi, e-posta istemcisi)
  const ext = (text, url) => `<a href="${esc(url)}" target="_blank" rel="noopener noreferrer">${esc(text)}</a>`;
  const mail = addr => `<a href="mailto:${esc(addr)}">${esc(addr)}</a>`;
  return `
  <section class="public-page landing">
    <p>Welcome to MRV-TR, the national system to report GHG emissions from ships according to the
      ${ext('EU MRV Regulation', 'https://eur-lex.europa.eu/eli/reg/2015/757/oj')}, the
      ${ext('EU ETS Directive for the Maritime sector', 'https://eur-lex.europa.eu/eli/dir/2003/87/oj')}, the
      ${ext('FuelEU Maritime Regulation', 'https://eur-lex.europa.eu/eli/reg/2023/1805/oj')}, and the
      ${ext('national legislation', 'https://www.mevzuat.gov.tr')}.</p>
    <p>To access the system, you should be either:</p>
    <ul>
      <li><b>Company</b> - a shipowner or any other organisation or persons which has assumed the responsibility for the operation of ships calling or departure from ports in the European Economic Area (EEA).</li>
      <li><b>Verifier</b> - a legal entity accredited by a national accreditation body under Regulation 765/2008, carrying out verification activities to assess the conformity of the documents transmitted by the Company.</li>
      <li><b>State</b> - state under whose laws the vessel is registered or licensed (Flag) or the national Administering Authority competent for EU MRV, ETS and Fuel EU legal frameworks.</li>
    </ul>
    <p>If you need support please check the <a href="#public/faq">FAQs</a> or contact the MRV-TR support team at
      ${supportMail()}</p>
    <div class="login-boxes">
      <div class="login-box">
        <h3>I am a registered user</h3>
        <button class="btn" id="loginBtn">Login</button>
        <a class="plink" href="#public/forgot-password">I have forgotten my password</a>
        <a class="plink" href="#public/forgot-username">I have forgotten my username</a>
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
    // MRV-TR için uyarlanmış geçici metin — kurumun hukuk birimi kesin metni verdiğinde değiştirilecek
    ['1. ACCESS TO MRV-TR SYSTEM',
     ['MRV-TR System is free for all eligible users. Access to the system may be suspended, or terminated at any time for any reason including, but not limited to actions that may lead to liability for the MRV-TR Administration. The Administration may revise the TOS at any time. The eligible users must accept these TOS each time they use the Service and it is their responsibility to review it for any changes.']],
    ['2. ACCEPTABLE USE OF THE SYSTEM',
     ['Any use of the MRV-TR System and any activities conducted online through the MRV-TR System shall not violate any applicable law or regulation. The MRV-TR Administration cannot accept any responsibility for any injury or loss that results from inaccurate, unsuitable, offensive, or illegal use of the MRV-TR System.']],
    ['3. DISCLAIMER',
     ["All legitimate users of the MRV-TR System shall acknowledge that the service may not be uninterrupted or error-free. However any 'downtime' of the MRV-TR System shall not exempt users from reporting the required ship emissions. Furthermore, if the MRV-TR System is used to aggregate automatically annual emissions, the users shall be responsible to check and amend if necessary any possible erroneous calculations."]],
    ['4. PERSONAL DATA PROTECTION',
     ['Any processing of personal data for the purposes of the MRV-TR System shall be carried out pursuant to the Law No. 6698 on the Protection of Personal Data (KVKK) and its secondary legislation.',
      'The data processed will not be re-used for an incompatible purpose. The MRV-TR Administration will only disclose information if that is necessary for the fulfilment of the purpose(s) identified and to explicitly mentioned (categories of) recipients.',
      'In any case, the data subjects have the right to object to the processing of their personal data on legitimate compelling grounds except when it is processed in order to comply with a legal obligation, or is to be used for a purpose for which they have given their unambiguous consent.',
      'The MRV-TR Administration shall only keep the data for the time necessary to fulfil the purpose of processing.',
      'The Data Subjects have the right of access to their personal data and the right to rectify any such data that is inaccurate or incomplete. Should the Data Subjects have any queries concerning the processing of their personal data, they shall address them to the data controller through the MRV-TR support team.',
      'The Data Subjects shall have right of recourse at any time to the Personal Data Protection Authority (KVKK).']],
  ];
  return `
    <section class="public-page">
      <h2 class="pub-title">Registration Disclaimer</h2>
      <p>Before you register as an MRV-TR user, please read the summary of its general terms and conditions of use set forth below. If you agree to these terms and conditions, please click "I Agree" to begin the registration process.</p>
      <div class="disclaimer">${S.map(([h, ps]) => `<h4>${esc(h)}</h4>${ps.map(p => `<p>${esc(p)}</p>`).join('')}`).join('')}</div>
      <div class="pub-center"><button class="btn" id="agreeBtn">I Agree</button></div>
    </section>`;
}

// THETIS "User registration form" (V01 Registration)
function renderRegistrationForm() {
  // H8: telefon alanı en fazla 40 karakter ve yalnız telefon karakterleri
  const inp = (id, ph, type = 'text') => `<input id="${id}" type="${type}" placeholder="${ph}" maxlength="${type === 'email' ? 256 : type === 'tel' ? 40 : 200}"${type === 'tel' ? ' pattern="[+]?[0-9 ()-]{1,40}" inputmode="tel"' : ''} autocomplete="off">`;
  const row = (label, field) => `<label class="k">${label} *</label>${field}`;
  $('#view').innerHTML = `<section class="public-page reg-page">
      <h2 class="pub-title">User registration form</h2>
      <p>In this form you can create a user account in MRV-TR. Once the account is created, you will be informed by email on further actions to activate your account.</p>
      <form class="reg-form" id="regForm" novalidate>
        <div class="reg-grid">
          ${row('Name', inp('rgName', 'Your name here'))}
          ${row('Email', inp('rgEmail', 'Your email here', 'email'))}
          ${row('Retype email', inp('rgEmail2', 'Retype your email here', 'email'))}
          ${row('Registering as', `<div class="reg-radios">${['Company', 'Verifier', 'Flag State'].map(v =>
            `<label><input type="radio" name="rgAs" value="${v}"> ${v}</label>`).join('')}</div>`)}
          ${row('Telephone', inp('rgPhone', 'Your telephone contact here', 'tel'))}
          ${row('Address', '<textarea id="rgAddress" rows="3" placeholder="Your address here" maxlength="500"></textarea>')}
          ${row('City', inp('rgCity', 'Your city of residence here'))}
          ${row('Country', `<select id="rgCountry" class="${''}"><option value="">Your country of residence here</option>${CFG_COUNTRIES.map(c => `<option>${esc(c)}</option>`).join('')}</select>`)}
          <span></span><label class="reg-robot"><input type="checkbox" id="rgRobot" aria-label="I'm not a robot"><span>I'm not a robot</span></label>
          <input type="text" id="rgWebsite" class="reg-hp" tabindex="-1" autocomplete="off" aria-hidden="true">
          <span></span><div><button type="submit" class="btn" id="rgCreate">Create user account</button> <a href="#public/eumrv" class="plink" id="rgCancel">Cancel</a>
            <p class="er-create-error" id="rgErr" role="alert" hidden></p></div>
        </div>
      </form></section>`;
  const v = id => $(id).value.trim();
  $('#rgCountry').onchange = e => e.target.classList.toggle('chosen', Boolean(e.target.value));
  $('#regForm').onsubmit = async e => {
    e.preventDefault();
    const err = $('#rgErr'), b = $('#rgCreate');
    err.hidden = true; b.disabled = true;
    try {
      const r = await api.register({ name: v('#rgName'), email: v('#rgEmail'), retypeEmail: v('#rgEmail2'),
        registeringAs: document.querySelector('input[name="rgAs"]:checked')?.value || '', telephone: v('#rgPhone'),
        address: v('#rgAddress'), city: v('#rgCity'), country: v('#rgCountry'), notRobot: $('#rgRobot').checked, website: $('#rgWebsite').value });
      // THETIS başarı sayfası metni (V01 / Flag State kayıt videoları)
      $('#view').innerHTML = `<section class="public-page reg-page">
          <div class="reg-done">You have successfully created an account in MRV-TR.<br>
            Please check your email for more instruction on how to Activate your account.<br>
            In case the account is not activated within 24 hours, the registration will be automatically discarded.<br>
            If you do not get any email, please contact the MRV-TR support team through the email ${supportMail()}</div>
          ${r.activationLink ? `<p class="reg-dev">No mail server is configured yet — <a href="${esc(r.activationLink)}">open the activation link</a>.</p>` : ''}
          <a href="#public/eumrv" class="reg-home">Continue to homepage</a></section>`;
      bindPublicLinks();
    } catch (ex) { err.textContent = (ex && ex.message) || 'The user account could not be created.'; err.hidden = false; b.disabled = false; }
  };
}

// THETIS "Activate user account": e-postadaki bağlantı → kullanıcı adı + parola
async function renderActivateAccount(token) {
  $('#view').innerHTML = '<section class="public-page reg-page"><h2 class="pub-title">Activate user account</h2><p role="status">Loading…</p></section>';
  let reg;
  try { reg = await api.registrationActivation(token); }
  catch (e) {
    $('#view').innerHTML = `<section class="public-page reg-page"><h2 class="pub-title">Activate user account</h2>
      <p role="alert">${esc((e && e.message) || 'This activation link is invalid or has expired.')}</p><a href="#public/eumrv" class="reg-home">Continue to homepage</a></section>`;
    return;
  }
  $('#view').innerHTML = `<section class="public-page reg-page">
      <h2 class="pub-title">Activate user account</h2>
      <form class="reg-form" id="actForm" novalidate><div class="reg-grid act-grid">
        <span class="k">Name</span><span class="reg-name">${esc(reg.name)}</span>
        <label class="k" for="acUser">Username</label><input id="acUser" maxlength="50" autocomplete="username">
        <label class="k" for="acPw">Password</label><input id="acPw" type="password" autocomplete="new-password">
        <label class="k" for="acPw2">Retype Password</label><input id="acPw2" type="password" autocomplete="new-password">
        <span></span><div><button type="submit" class="btn" id="acSubmit">Submit</button><p class="er-create-error" id="acErr" role="alert" hidden></p></div>
      </div></form></section>`;
  $('#actForm').onsubmit = async e => {
    e.preventDefault();
    const err = $('#acErr'), b = $('#acSubmit');
    err.hidden = true; b.disabled = true;
    try {
      await api.activateRegistration(token, $('#acUser').value.trim(), $('#acPw').value, $('#acPw2').value);
      $('#view').innerHTML = `<section class="public-page reg-page">
          <div class="reg-done">Your password has been recorded and your account is now activated.<br>Please check your email for further instructions.<br>
            If you do not get any email, please contact the MRV-TR support team through the email ${supportMail()}</div>
          <a href="#public/eumrv" class="reg-home">Continue to homepage</a></section>`;
      bindPublicLinks();
    } catch (ex) { err.textContent = (ex && ex.message) || 'The account could not be activated.'; err.hidden = false; b.disabled = false; }
  };
}

function faqPage() {
  return `
    <section class="public-page">
      <h2 class="pub-title">FAQ</h2>
      <div class="faq">${FAQ_ITEMS().map((f, i) => `
        <div class="faq-item${i === state.faqOpen ? ' open' : ''}">
          <div class="faq-q" data-i="${i}"><span>${esc(f.q)}</span><span class="faq-sign"></span></div>
          <div class="faq-a">${f.a}</div>
        </div>`).join('')}</div>
    </section>`;
}

// THETIS "I have forgotten my password / username": e-postaya sıfırlama bağlantısı / kullanıcı adı
function renderForgot(password) {
  const title = password ? 'Forgotten password' : 'Forgotten username';
  $('#view').innerHTML = `<section class="public-page login-page"><h2 class="pub-title">${title}</h2>
      <form class="login-form" id="fgForm" novalidate><div class="login-grid">
        <label for="fgIn">${password ? 'Username or email' : 'Email'}</label><input id="fgIn" maxlength="256" autocomplete="${password ? 'username' : 'email'}">
        <span></span><div><button type="submit" class="btn" id="fgGo">Submit</button>
          <p class="er-create-error" id="fgErr" role="alert" hidden></p><p class="fg-msg" id="fgMsg" role="status" hidden></p></div>
      </div></form><a href="#public/login" class="reg-home">Back to login</a></section>`;
  $('#fgForm').onsubmit = async e => {
    e.preventDefault();
    const err = $('#fgErr'), msg = $('#fgMsg'), b = $('#fgGo'), v = $('#fgIn').value.trim();
    err.hidden = true; msg.hidden = true;
    if (!v) { err.textContent = password ? 'Please enter your username or email.' : 'Please enter your email.'; err.hidden = false; return; }
    b.disabled = true;
    try {
      const r = password ? await api.forgotPassword(v) : await api.forgotUsername(v);
      // e-posta sunucusu yapılandırılmadıysa (geliştirme) bağlantı / kullanıcı adı burada gösterilir
      msg.innerHTML = esc(r.message) + (r.resetLink ? `<br><a href="${esc(r.resetLink)}">Define a new password</a>` : '')
        + (r.username ? `<br>Username: <b>${esc(r.username)}</b>` : '');
      msg.hidden = false;
    } catch (ex) { err.textContent = (ex && ex.message) || 'The request could not be sent.'; err.hidden = false; }
    b.disabled = false;
  };
  $('#fgIn').focus();
}
function renderResetPassword(userId, token) {
  $('#view').innerHTML = `<section class="public-page reg-page"><h2 class="pub-title">Define a new password</h2>
      <form class="reg-form" id="rpForm" novalidate><div class="reg-grid act-grid">
        <label class="k" for="rpPw">Password</label><input id="rpPw" type="password" autocomplete="new-password">
        <label class="k" for="rpPw2">Retype Password</label><input id="rpPw2" type="password" autocomplete="new-password">
        <span></span><div><button type="submit" class="btn" id="rpGo">Submit</button><p class="er-create-error" id="rpErr" role="alert" hidden></p></div>
      </div></form></section>`;
  $('#rpForm').onsubmit = async e => {
    e.preventDefault();
    const err = $('#rpErr'), b = $('#rpGo');
    err.hidden = true; b.disabled = true;
    try {
      const r = await api.resetPassword(userId, token, $('#rpPw').value, $('#rpPw2').value);
      $('#view').innerHTML = `<section class="public-page reg-page"><div class="reg-done">${esc(r.message)}</div>
        <a href="#public/login" class="reg-home">Continue to login</a></section>`;
    } catch (ex) { err.textContent = (ex && ex.message) || 'The password could not be recorded.'; err.hidden = false; b.disabled = false; }
  };
  $('#rpPw').focus();
}

function renderPublic(page, sub, sub2) {
  document.querySelectorAll('#pubHeader nav.main a').forEach(a => a.classList.toggle('active', a.dataset.pub === page));
  // aktivasyon sayfası: üst çubukta yalnız logo (THETIS "Activate user account")
  document.body.classList.toggle('pub-bare', page === 'activate' || page === 'change-password' || page === 'reset-password');
  if (page === 'eumrv') {
    $('#view').innerHTML = publicLanding();
    // Ana sayfadaki Login de sağ üstteki gerçek girişi (kullanıcı adı + parola) açar
    $('#loginBtn').onclick = e => { e.stopPropagation(); openLogin(); };   // → #public/login
    $('#registerBtn').onclick = () => { location.hash = '#public/register'; };
    bindPublicLinks();
  } else if (page === 'emission-report') {
    renderListPage('emissionReport');
  } else if (page === 'register' && sub === 'form' && state.registerAgreed) {
    renderRegistrationForm();
  } else if (page === 'register') {
    // H9: kayıt formu yalnız sözleşme kabul edildikten sonra açılır (adres çubuğuyla atlanamaz)
    if (sub === 'form') { location.replace('#public/register'); return; }
    $('#view').innerHTML = registerPage();
    $('#agreeBtn').onclick = () => { state.registerAgreed = true; location.hash = '#public/register/form'; };
    bindPublicLinks();
  } else if (page === 'activate') {
    renderActivateAccount(sub || '');
  } else if (page === 'login') {
    renderLoginForm();
  } else if (page === 'forgot-password' || page === 'forgot-username') {
    renderForgot(page === 'forgot-password');
  } else if (page === 'reset-password') {
    renderResetPassword(decodeURIComponent(sub || ''), decodeURIComponent(sub2 || ''));
  } else if (page === 'change-password') {
    if (PENDING_PW_USER) renderChangePassword(PENDING_PW_USER); else location.hash = '#public/login';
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
  accreditations: '<svg viewBox="0 0 24 24"><circle cx="12" cy="9" r="5"/><path d="M9 13.5 7.5 21l4.5-2.5 4.5 2.5-1.5-7.5"/></svg>',
  ruleprofiles: '<svg viewBox="0 0 24 24"><path d="M5 4h14v16H5z"/><path d="M8 8h8M8 12h8M8 16h5"/></svg>',
  flagstates: '<svg viewBox="0 0 24 24"><path d="M5 21V4M5 4h11l-2 4 2 4H5"/></svg>',
  users: '<svg viewBox="0 0 24 24"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.8 3.2-6 6.5-6s5.9 2.2 6.5 6M16 4.5a3.5 3.5 0 0 1 0 7M18 14c2 .8 3.2 2.8 3.5 6"/></svg>',
  announcements: '<svg viewBox="0 0 24 24"><path d="M4 10v4h3l6 4V6L7 10zM16.5 9a4 4 0 0 1 0 6M19 6.5a7.5 7.5 0 0 1 0 11"/></svg>',
  myfleet: '<svg viewBox="0 0 24 24"><path fill="currentColor" stroke="none" d="M2 14h20l-3 5H5zM6 13l1.6-3.5h8.2L18 13zM9.5 9V6.5h3V9z"/></svg>',
  mycompanies: '<svg viewBox="0 0 24 24"><rect x="3" y="5" width="18" height="14" rx="1"/><path d="M3 10h18M3 14.5h18M8 10v9"/></svg>',
  maps: '<svg viewBox="0 0 24 24"><path d="M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z"/><path d="M9 4v14M15 6v14"/></svg>',
  compliance: '<svg viewBox="0 0 24 24"><path d="M12 4v16M8 20h8M5 7h14M5 7l-3 6.5h6zM19 7l-3 6.5h6zM2 13.5a3 3 0 0 0 6 0M16 13.5a3 3 0 0 0 6 0"/></svg>',
  config: '<svg viewBox="0 0 24 24"><path d="M4 20l9-9M15 4l5 5-3 1-3-3zM4 4l16 16M4 4h3v3"/></svg>',
  support: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/></svg>',
  verifier: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.5 12l2.2 2.2L15.5 9.5"/></svg>',
  verification: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.5 12l2.2 2.2L15.5 9.5"/></svg>',
  flagfleet: '<svg viewBox="0 0 24 24"><path d="M6 3v18M6 4h12l-2.5 3.5L18 11H6"/></svg>',
  oversight: '<svg viewBox="0 0 24 24"><path d="M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6-10-6-10-6z"/><circle cx="12" cy="12" r="3"/></svg>',
  quality: '<svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.6-3 7.8-7 9-4-1.2-7-4.4-7-9V6z"/><path d="M8.7 12l2.2 2.2 4.4-4.6"/></svg>',
  mplans: '<svg viewBox="0 0 24 24"><path d="M7 3h7l5 5v13H7z"/><path d="M14 3v5h5M9.5 13l1.8 1.8 3.4-3.6"/></svg>',
  ereports: '<svg viewBox="0 0 24 24"><path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4M9 12h6M9 15h6M9 18h4"/></svg>',
};
const NAV_LABEL = {
  accreditations: 'Accreditations', flagstates: 'Flag States', users: 'Users', ruleprofiles: 'Rule profiles', announcements: 'Announcements', myfleet: 'My Fleet', mycompanies: 'My Companies', maps: 'Maps', compliance: 'Compliance Balances', config: 'Config',
  support: 'Support', verifier: 'Verifier', verification: 'Verification', flagfleet: 'Flag Fleet', oversight: 'Oversight',
  quality: 'Data Quality', mplans: 'Monitoring Plans', ereports: 'Emission Reports',
};
const ROLES = {
  company:   { who: 'Arkas Denizcilik ve Nakliyat A.S.', sub: 'Company, Config Administrator, ver 12.1.2',
               nav: ['myfleet', 'mycompanies', 'config', 'support'], home: '#private/mycompanies' },
  verifier:  { who: 'DNV', sub: 'Verifier, ver 12.1.2',
               nav: ['myfleet', 'mycompanies', 'config', 'support'], home: '#private/myfleet' },
  flagstate: { who: 'Republic of Türkiye', sub: 'Flag, Self register',
               nav: ['myfleet', 'config', 'support'], home: '#private/myfleet' },
  sysadmin:  { who: 'System Administrator', sub: 'System admin', nav: ['accreditations', 'flagstates', 'users', 'ruleprofiles', 'announcements', 'support'], home: '#private/accreditations' },
  authority: { who: 'Administering Authority', sub: 'Authority / Administrator, ver 12.1.2',
               nav: ['oversight', 'config', 'support'], home: '#private/oversight' },
};
const ROLE_LABEL = { company: 'Company', verifier: 'Verifier', flagstate: 'Flag State', authority: 'Administering Authority', sysadmin: 'System admin' };

function renderNav() {
  const R = ROLES[state.role];
  $('#privNav').innerHTML = R.nav.map(k => `<a lang="en" href="#private/${k}" data-nav="${k}">${NAV_SVG[k]}${NAV_LABEL[k]}</a>`).join('');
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
// Yetkili idare › Oversight: kendisine sunulmuş planlar ve raporlar (sunucu süzer; görüntüleme ≠ karar)
async function renderRealOversight() {
  $('#view').innerHTML = '<section class="wsec"><p role="status">Loading…</p></section>';
  let plans = [], reports = [];
  try { plans = (await api.monitoringPlans()).plans || []; } catch (e) { /* yok */ }
  try { reports = (await api.emissionReports()).reports || []; } catch (e) { /* yok */ }
  if (!location.hash.startsWith('#private/oversight') && location.hash !== '') return;
  const stat = (n, l) => `<div class="stat"><div class="n">${n}</div><div class="l">${l}</div></div>`;
  const awaiting = reports.filter(r => r.status === 'IdareyeSunuldu');
  const ships = new Set([...plans.map(p => p.imo), ...reports.map(r => r.imo)]);
  const grid = (cols, rows) => `<div class="tablewrap"><table class="vtable left"><thead><tr><th style="width:120px"></th>${cols.map(c => `<th>${c}</th>`).join('')}</tr></thead>
    <tbody>${rows.length ? rows.join('') : `<tr><td colspan="${cols.length + 1}">No records found!</td></tr>`}</tbody></table></div>`;
  $('#view').innerHTML = messageBoardHtml('oversight') + `
    <section class="wsec">
      <h2 class="wsec-title" style="margin-top:14px">Oversight</h2>
      <div class="stat-row">
        ${stat(ships.size, 'Ships monitored')}${stat(plans.length, 'Monitoring plans submitted')}
        ${stat(reports.length, 'Emission reports verified')}${stat(reports.filter(r => r.docStatus && r.docStatus !== 'Invalid').length, 'DoCs issued')}${stat(awaiting.length, 'Reports awaiting acceptance')}
      </div>
      <h3 class="wsec-title">Monitoring plans — submitted to the administering authority</h3>
      ${grid(['IMO', 'Name', 'Regime', 'Version', 'MP Status'], plans.map(p => `<tr><td class="act"><button class="actbtn" data-ov-mp="${esc(p.id)}" data-imo="${esc(p.imo)}">View</button></td>
        <td>${esc(p.imo)}</td><td>${esc(p.shipName || '')}</td><td>${esc(REGIME_LABEL[p.regime] || p.regime)}</td><td>${esc(p.version)}</td><td>${esc(MP_STATUS_EN[p.status] || p.status)}</td></tr>`))}
      <h3 class="wsec-title">Emission reports — submitted to the administering authority</h3>
      ${grid(['IMO', 'Name', 'Regime', 'ER Status', 'DoC', 'Reporting Period'], reports.map(r => `<tr><td class="act"><button class="actbtn" data-ov-er="${esc(r.id)}">View</button></td>
        <td>${esc(r.imo)}</td><td>${esc(r.shipName || '')}</td><td>${esc(REGIME_LABEL[r.regime] || r.regime)}</td><td>${esc(erDetailStatus(r.status))}</td>
        <td>${r.docStatus ? `${esc(r.docStatus)}${r.docExpiryDate ? ` (until ${esc(fmtDMY(r.docExpiryDate))})` : ''}` : ''}</td><td>${esc(r.period)}</td></tr>`))}
    </section>`;
  bindMessageBoard('oversight');
  document.querySelectorAll('[data-ov-er]').forEach(b => b.onclick = () => { location.hash = erDetailPath(b.dataset.ovEr); });
  document.querySelectorAll('[data-ov-mp]').forEach(b => b.onclick = () => { location.hash = mpPath(b.dataset.imo, b.dataset.ovMp); });
}
function renderOversight() {
  if (CURRENT_ME) return renderRealOversight();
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

/* ===================== Yakıt türleri (ekran sözlüğü) ===================== */
// Yalnız ad ve metan yakıtı bilgisi: emisyon faktörleri, metan kayması, kapsam / geçiş oranları ve GWP kural profilindedir ve hesap
// SUNUCUDA, faaliyet tarihinde yürürlükteki kural sürümüyle yapılır (sefer kaydı, önizleme, rapor). Ekran katsayı tablosu tutmaz.
const FUEL_TYPES = {
  HFO: { label: 'HFO (ISO 8217 RME–RMK)', methane: false },
  LFO: { label: 'LFO (ISO 8217 RMA–RMD)', methane: false },
  MDO: { label: 'MDO/MGO (ISO 8217 DMX–DMB)', methane: false },
  LNG: { label: 'LNG', methane: true },
  LPGb: { label: 'LPG (Butane)', methane: false },
  LPGp: { label: 'LPG (Propane)', methane: false },
  Methanol: { label: 'Methanol (fossil)', methane: false },
  HVO: { label: 'HVO', methane: false },
  BioLNG: { label: 'Bio-LNG', methane: true },
  Biodiesel: { label: 'Biodiesel', methane: false },
  eLNG: { label: 'e-LNG', methane: true },
  ediesel: { label: 'e-diesel', methane: false },
};
// Sefer kategorileri (AB MRV / ETS kapsamı); oranları kural profilinde
const SCOPE_CATEGORIES = ['EU–EU', 'EU→non-EU', 'non-EU→EU', 'Within port', 'Out of scope'];

// Seferlerin yakıt satırları SUNUCUDA, her seferin (varış) tarihinde yürürlükteki kural sürümüyle hesaplanır — sefer kaydıyla aynı hesap.
// Satırın kullandığı MRV sürümünün değerleri (yakıt faktörleri, metan kayması) yalnız gösterim için gelir.
async function serverFuelLines(voyages, period) {
  // miktarı henüz bilinmeyen satır hesaplanmaz (rapor da bu yüzden gönderilemez; uyarısı rapor ekranında)
  const src = voyages.flatMap(voyage => (voyage.fuels || []).filter(fuel => fuel.mass != null)
    .map(fuel => ({ voyage, fuel, date: String(voyage.arrivalDate || voyage.departureDate).slice(0, 10) })));
  if (!src.length) return [];
  const r = await api.computeEmissions(src.map(({ voyage, fuel, date }) => ({ fuelKey: fuel.fuelKey, mass: +fuel.mass || 0, machine: fuel.machine,
    category: fuel.category, redII: Boolean(fuel.redII), date, iceClass: Boolean(voyage.iceClass) })), +period, false);
  const params = {};
  await Promise.all([...new Set(r.lines.map(line => line.ruleVersions.mrv))].map(async version => {
    const at = src[r.lines.findIndex(line => line.ruleVersions.mrv === version)].date;
    params[version] = (await api.ruleProfileInForce('Mrv', at)).parameters;
  }));
  return src.map((x, i) => ({ ...x, result: r.lines[i], version: r.lines[i].ruleVersions.mrv, factors: params[r.lines[i].ruleVersions.mrv] }));
}

/* ===================== M4: İzleme Planları — durum makinesi (rapor Tablo 26, YG-021…027) ===================== */
const MP_STATUS_TR = {
  Taslak: 'Taslak', Dogrulayicida: 'Doğrulayıcıda', Degerlendirildi: 'Değerlendirildi',
  Revizyonda: 'Revizyonda', GuncelligiYitirdi: 'Güncelliğini yitirdi', IdareyeSunuldu: 'İdareye sunuldu',
  Eskidi: 'Eskidi (Outdated)', Silindi: 'Silindi',
};
const MP_STATUS_PILL = {
  Taslak: 'gray', Dogrulayicida: 'blue', Degerlendirildi: 'teal',
  Revizyonda: 'red', GuncelligiYitirdi: 'gray', IdareyeSunuldu: 'amber', Eskidi: 'gray', Silindi: 'gray',
};
const MP_TRIG_TR = {
  Olusturuldu: 'Oluşturuldu', SurumDegisimi: 'Sürüm değişimi (üstü örtüldü)',
  DogrulayiciyaGonder: 'Doğrulayıcıya gönderildi', Degerlendir: 'Değerlendirildi (olumlu)',
  RevizyonIste: 'Revizyon istendi', RevizyonaAl: 'Revizyona alındı', IdareyeSun: 'İdareye sunuldu',
  YenidenDogrula: 'Yeniden doğrulandı (Revalidate)', Sil: 'Silindi', Eskit: 'Eskidi (1 yıl)',
};
// Tetikleyici → { uç nokta, etiket, bu eylemi yapan rol } (gönderim ≠ doğrulama)
const MPLAN_ACTIONS = {
  DogrulayiciyaGonder: { ep: 'submit', label: 'Doğrulayıcıya gönder', role: 'company' },
  RevizyonaAl:         { ep: 'revise', label: 'Revizyona al', role: 'company' },
  IdareyeSun:          { ep: 'submit-to-authority', label: 'İdareye sun', role: 'company' },
  YenidenDogrula:      { ep: 'revalidate', label: 'Yeniden doğrula (Revalidate)', role: 'company' },
  Sil:                 { ep: 'delete', label: 'Sil', role: 'company' },
  Degerlendir:         { ep: 'assess', label: 'Değerlendir (olumlu)', role: 'verifier' },
  RevizyonIste:        { ep: 'request-revision', label: 'Revizyon iste', role: 'verifier' },
};
const mpTime = s => { try { return new Date(s).toLocaleString('tr-TR'); } catch (e) { return s; } };

const MEASURING_EQUIPMENT_TABLE = {
  label: 'Measuring equipment', singular: 'measurement equipment',
  fields: [
    ['name', 'Measuring equipment', 200, true], ['appliedTo', 'Applied to', 200],
    ['technicalDescription', 'Technical description', 2000, false, true],
  ],
};
const EMISSION_SOURCES_TABLE = {
  label: 'Emission sources', singular: 'emission source', variant: 'er-sources-grid',
  fields: [
    ['number', 'Number', 100], ['identification', 'Identification', 200, true],
    ['sourceClass', 'Emission Source Class', 200], ['fuelTypes', 'Potential fuel types to be used | Legal Framework', 1000, false, true],
    ['monitoringMethod', 'Monitoring method', 200], ['equipmentDescription', 'Measuring equipment description', 1000, false, true],
    ['uncertainty', 'Level of uncertainty +/- [%]', 100], ['technicalDescription', 'Other technical description', 2000, false, true],
  ],
};

function monitoringTableRows(table, items, actions) {
  if (!items.length) return `<tr><td colspan="${table.fields.length}">No records found!</td></tr>`;
  return items.map((item, index) => `<tr>${actions
    ? `<td class="er-equipment-row-actions"><button type="button" class="btn split" data-monitoring-row="${index}">Actions<i></i></button></td>` : ''}
    ${table.fields.map(([key]) => `<td>${esc(table.display ? table.display(item, key) : item[key])}</td>`).join('')}</tr>`).join('');
}

function monitoringTableHtml(table, items, editable, fromPlan = false) {
  const disabled = editable ? '' : ' disabled title="Report is locked (submitted to verifier) — only a draft report can be edited."';
  const actions = editable && fromPlan && items.length > 0;
  return `<section class="er-equipment" aria-label="${table.label}">
    <div class="er-equipment-table-wrap" role="region" aria-label="${table.label} table" tabindex="0">
      <table class="er-equipment-grid ${table.variant || ''}"><thead><tr>
        ${actions ? '<th scope="col" class="er-equipment-row-actions" aria-label="Actions"></th>' : ''}
        ${table.fields.map(([, label]) => `<th scope="col">${label}</th>`).join('')}
        </tr></thead><tbody>${monitoringTableRows(table, items, actions)}</tbody></table></div>
    <div class="er-equipment-actions"><button type="button" class="btn" data-monitoring-add${disabled}>Add ${table.singular}</button>
      ${fromPlan ? `<button type="button" class="btn" data-monitoring-import${disabled}>Load table from MP</button>` : ''}
    </div><p class="er-equipment-status" role="status" hidden></p></section>`;
}

function openMonitoringTableForm(table, saveEntry, onSaved, item) {
  const fields = table.fields.map(([key, label, max, required, multiline]) => {
    const attrs = `id="monitoringField-${key}" name="${key}" maxlength="${max}"${required ? ' required' : ''}`;
    const value = esc(item?.[key]);
    const field = multiline ? `<textarea ${attrs} rows="3">${value}</textarea>` : `<input ${attrs} value="${value}">`;
    return `<div><label for="monitoringField-${key}">${label}${required ? ' *' : ''}</label>${field}</div>`;
  }).join('');
  const title = item ? `Edit ${table.singular}` : `Add ${table.singular}`;
  const dialog = modal(title, `<form class="er-equipment-form${table.variant ? ' er-source-form' : ''}" id="monitoringTableForm">
      ${fields}<p class="er-equipment-status" role="alert" hidden></p></form>`,
    '<button type="submit" form="monitoringTableForm" class="btn">Save</button><button type="button" class="btn" data-monitoring-close>Close</button>',
    { className: 'er-equipment-dialog' });
  const form = $('form', dialog.el);
  const save = $('[type="submit"]', dialog.el);
  const status = $('.er-equipment-status', form);
  const required = $('[required]', form);
  const setBusy = bindPendingDialog(dialog, '[data-monitoring-close]');
  required.oninput = () => required.setCustomValidity('');
  form.onsubmit = async event => {
    event.preventDefault();
    if (save.disabled) return;
    const value = Object.fromEntries([...new FormData(form)].map(([key, text]) => [key, text.trim()]));
    if (!value[required.name]) {
      required.setCustomValidity(i18n('Enter a value for this field.'));
      required.reportValidity();
      return;
    }
    save.disabled = true;
    setBusy(true);
    status.hidden = true;
    try {
      const result = await saveEntry(value);
      setBusy(false);
      dialog.close();
      onSaved(result);
    } catch (error) {
      status.textContent = error.message || 'Could not save the entry.';
      status.hidden = false;
    } finally {
      save.disabled = false;
      setBusy(false);
    }
  };
  required.focus();
}

function bindPendingDialog(dialog, closeSelector, onClose) {
  const close = $(closeSelector, dialog.el);
  const exit = $('.modal-x', dialog.el);
  const dismiss = dialog.close;
  dialog.close = () => {
    if (close.disabled) return;
    dismiss();
    onClose?.();
  };
  close.onclick = exit.onclick = dialog.close;
  dialog.el.addEventListener('click', event => {
    if (event.target !== dialog.el) return;
    event.stopImmediatePropagation();
    dialog.close();
  }, true);
  return busy => { close.disabled = exit.disabled = busy; };
}

function confirmMonitoringPlanImport(loadData, onLoaded, onClose) {
  const dialog = modal('Confirm data overwritted from MP',
    '<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>' +
      '<p>Please note that loading table from Monitoring Plan will override any data already entered in ' +
      'tabs Measuring equipment and Emission sources.</p>' +
      '<p>Please confirm loading data previously recorded in the MP.</p>' +
      '<p class="er-equipment-status" role="alert" hidden></p></div>',
    '<button type="button" class="btn" data-mp-import-confirm>Confirm</button><button type="button" class="btn" data-mp-import-cancel>Cancel</button>',
    { className: 'annual-fill-dialog' });
  const confirmButton = $('[data-mp-import-confirm]', dialog.el);
  const status = $('.er-equipment-status', dialog.el);
  const setBusy = bindPendingDialog(dialog, '[data-mp-import-cancel]', onClose);
  confirmButton.onclick = async () => {
    if (confirmButton.disabled) return;
    confirmButton.disabled = true;
    setBusy(true);
    status.hidden = true;
    try {
      const result = await loadData();
      setBusy(false);
      dialog.close();
      onLoaded(result);
    } catch (error) {
      status.textContent = error.message || 'Could not load data from the monitoring plan.';
      status.hidden = false;
    } finally {
      confirmButton.disabled = false;
      setBusy(false);
    }
  };
  confirmButton.focus();
}

function bindMonitoringTable(section, table, initialItems, actions) {
  if (!section || !actions.add) return;
  const add = $('[data-monitoring-add]', section);
  const load = $('[data-monitoring-import]', section);
  const notice = $('.er-equipment-status', section);
  const body = $('tbody', section);
  const header = $('thead tr', section);
  let items = initialItems;
  function showStatus(message, role = 'status') {
    notice.textContent = message;
    notice.setAttribute('role', role);
    notice.hidden = !message;
  }
  function refresh(result) {
    items = actions.apply(result);
    const menuColumn = Boolean(actions.edit && items.length);
    const heading = $('.er-equipment-row-actions', header);
    if (menuColumn && !heading) header.insertAdjacentHTML('afterbegin', '<th scope="col" class="er-equipment-row-actions" aria-label="Actions"></th>');
    if (!menuColumn) heading?.remove();
    body.innerHTML = monitoringTableRows(table, items, menuColumn);
  }
  const openForm = actions.form || ((saveFn, done, item) => openMonitoringTableForm(table, saveFn, done, item));
  add.onclick = () => openForm(actions.add, result => {
    refresh(result);
    showStatus(result.added ? 'Entry saved.' : 'This entry is already in the table.');
    add.focus();
  });
  if (load && actions.load) load.onclick = () => confirmMonitoringPlanImport(actions.load, result => {
    refresh(result);
    showStatus('Tables loaded from the monitoring plan.');
  }, () => load.focus());
  if (!actions.edit) return;
  body.onclick = event => {
    const button = event.target.closest('[data-monitoring-row]');
    if (!button) return;
    event.stopPropagation();
    const item = items[Number(button.dataset.monitoringRow)];
    popup(button, '<div class="item" data-go="edit">Edit</div><div class="item" data-go="delete">Delete</div>', async action => {
      if (action === 'edit') {
        openForm(value => actions.edit(item.id, value), result => {
          refresh(result);
          showStatus('Entry saved.');
        }, item);
        return;
      }
      if (!window.confirm('Delete this ' + table.singular + '?')) return;
      button.disabled = true;
      try {
        refresh(await actions.remove(item.id));
        showStatus('Entry deleted.');
        add.focus();
      } catch (error) {
        showStatus(error.message || 'Could not delete the entry.', 'alert');
      } finally { button.disabled = false; }
    });
  };
}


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
      <div><b>${esc(p.shipName)}</b> · IMO ${esc(p.imo)} · ${esc(REGIME_LABEL[p.regime] || p.regime)} · s.${esc(p.version)}${p.title ? ' · ' + esc(p.title) : ''}</div>
      <span style="display:flex;gap:8px;align-items:center"><a class="btn" href="${mpPath(p.imo, p.id)}">View</a>
        <span class="spill ${MP_STATUS_PILL[p.status] || 'gray'}">${esc(MP_STATUS_TR[p.status] || p.status)}</span></span>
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
        <tbody>${evs}</tbody></table></div></details>
    ${Array.isArray(p.equipment) ? `<details><summary>Measuring equipment</summary>
      ${monitoringTableHtml(MEASURING_EQUIPMENT_TABLE, p.equipment, p.canEditEquipment)}</details>` : ''}
    ${Array.isArray(p.sources) ? `<details><summary>Emission sources</summary>
      ${monitoringTableHtml(EMISSION_SOURCES_TABLE, p.sources, p.canEditEquipment)}</details>` : ''}`;
  body.querySelectorAll('[data-mp-act]').forEach(b => b.onclick = () => mpDoAction(b.dataset.mpId, b.dataset.mpAct, b));
  if (p.canEditEquipment) {
    bindMonitoringTable($('[aria-label="Measuring equipment"]', body), MEASURING_EQUIPMENT_TABLE, p.equipment, {
      add: equipment => api.addPlanEquipment(id, equipment), apply: result => result.items,
    });
    bindMonitoringTable($('[aria-label="Emission sources"]', body), EMISSION_SOURCES_TABLE, p.sources, {
      add: source => api.addPlanEmissionSource(id, source), apply: result => result.items,
    });
  }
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
  SurumUretildi: 'Document version generated',
  // arayüz dili İngilizce (THETIS) — geçmiş tablosu da İngilizce
  Olusturuldu: 'Created', Gonder: 'Submitted to Verifier', DogrulamayaBasla: 'Verification started',
  DuzeltmeIste: 'Returned to Company', OlumsuzSonucla: 'Verified as Not Compliant', Dogrula: 'Verified as Satisfactory',
  YenidenDuzenle: 'Revised by Company', IdareyeSun: 'Submitted to Administering Authority', EkBilgiIste: 'Additional information requested',
  EkBilgiYanitla: 'Additional information provided', KararOncesiDuzeltmeIste: 'Correction requested before decision',
  IdariKararVer: 'Administrative decision taken', KararSonrasiDuzelt: 'Corrected after decision',
};

const ER_DETAIL_TABS = [
  ['particulars', 'ER particulars'], ['ship', 'Ship, Company and Verifier details'],
  ['equipment', 'Measuring equipment'], ['sources', 'Emission sources'],
  ['results', 'Annual monitoring results'], ['findings', 'Misstatements or Non-conformities'],
  ['report-revision', 'Emission Report revision'], ['verification-revision', 'Verification Report revision'],
  ['docs', 'Docs'],
];
const ER_DETAIL_STATUS = {
  Taslak: 'Draft', Gonderildi: 'Submitted to Verifier', Dogrulamada: 'Under verification',
  DuzeltmeIstendi: 'Under Revision', OlumsuzSonuclandi: 'Not Compliant',
  Dogrulandi: 'Verified as Satisfactory', IdareyeSunuldu: 'Submitted to Administering Authority', IdariKararVerildi: 'Authority decision issued',
};
// THETIS FuelEU report sekmeleri (FuelEU report tutorial)
const FEU_DETAIL_TABS = [
  ['particulars', 'FEU RP particulars'], ['ship', 'Ship, Company and Verifier details'], ['consumers', 'Fuel Consumers'],
  ['results', 'Annual monitoring results'], ['findings', 'Verification Findings'], ['noncompliant', 'Non-compliant Port-Calls'],
  ['report-revision', 'FEU RP Revision'], ['verification-revision', 'Verification Report Revision'], ['ghg', 'Energy GHG Intensity'], ['docs', 'Docs'],
];
const erDetailPath = (id, tab = 'particulars') => `#private/ereports/${encodeURIComponent(id)}/${tab}`;
// H37 / H38: idarenin rapor ekranındaki karar adımları ve gerekçe pencereleri
const ER_AUTHORITY_ACTIONS = [['EkBilgiIste', 'Request additional information'], ['KararOncesiDuzeltmeIste', 'Request correction'], ['IdariKararVer', 'Administrative decision']];
const ER_NOTE_ACTIONS = {
  EkBilgiIste: ['Request additional information', 'Information requested', 'The report status does not change. The company is notified by email and responds from the report.'],
  KararOncesiDuzeltmeIste: ['Request correction before decision', 'Reason for the correction', 'The report status will be changed to <b>Under Revision</b> and a new revision is opened. The company is notified by email.'],
  IdariKararVer: ['Administrative decision', 'Decision', 'The report status will be changed to <b>Administrative decision taken</b>. The company is notified by email.'],
  EkBilgiYanitla: ['Respond to information request', 'Your response', 'Your response is recorded in the report history and sent to the Administering Authority by email.'],
};
// B1: saklanan rapor sürümünü resmî PDF belgesi olarak indir (ekran dökümü değil, o sürümün içeriği)
// Güncel rapor da aynı biçimde sunucudan alınır (sefer emisyonları ve yıllık göstergeler dahil)
async function erCurrentDocument(id) {
  try { return await api.reportCurrentDocument(id); } catch (e) { toast((e && e.message) || 'The report could not be loaded.'); return null; }
}
const ER_DOC_LABEL = { name: 'Name', appliedTo: 'Applied to', technicalDescription: 'Technical description', type: 'Type', sourceType: 'Source type',
  sourceClass: 'Source class', fuels: 'Fuel types', fuelTypes: 'Fuel types', identification: 'Identification', power: 'Rated power [kW]', year: 'Year of installation' };
const erDocLabel = k => ER_DOC_LABEL[k] || String(k).replace(/([a-z])([A-Z])/g, '$1 $2').replace(/^./, c => c.toUpperCase());
function erPrintSnapshot(s, version) {
  if (!s) return;
  const n = (v, d = 2) => v == null || v === '' ? '' : Number(v).toLocaleString('en-US', { minimumFractionDigits: d, maximumFractionDigits: d });
  const rowsOf = list => {
    const items = (list || []).map(x => Object.fromEntries(Object.entries(x).filter(([k]) => k !== 'id')));
    if (!items.length) return '<p>No records.</p>';
    const keys = Object.keys(items[0]);
    const cell = v => esc(v == null ? '' : Array.isArray(v) ? v.join(', ') : typeof v === 'object' ? Object.values(v).filter(x => x != null && x !== '').join(', ') : v);
    return `<table><thead><tr>${keys.map(k => `<th>${esc(erDocLabel(k))}</th>`).join('')}</tr></thead><tbody>${items.map(x => `<tr>${keys.map(k => `<td>${cell(x[k])}</td>`).join('')}</tr>`).join('')}</tbody></table>`;
  };
  const kv = rows => `<table class="kv"><tbody>${rows.map(([k, v]) => `<tr><td class="k">${esc(k)}</td><td>${esc(v ?? '')}</td></tr>`).join('')}</tbody></table>`;
  const st = ER_DETAIL_STATUS[s.status] || s.status;
  const feu = s.regime === 'FuelEu';
  const a = s.annual;
  const voyages = s.voyages || [];
  const dt = (d, t) => [d ? fmtDMY(d) : '', t || ''].filter(Boolean).join(' ');
  const html = `
    <h1>${esc(feu ? 'FuelEU Report' : 'Emission Report')} — document version ${esc(version)}</h1>
    ${kv([['Ship', `${s.ship?.name || ''} (IMO ${s.ship?.imo || ''})`], ['Ship type', s.ship?.shipType || ''], ['Flag', s.ship?.flag || ''], ['Company', s.company || ''],
      ['Reporting period', `${s.period}${s.partialFrom ? ` (${fmtDMY(s.partialFrom)} – ${fmtDMY(s.partialTo)})` : ''}`],
      ['Status at this version', st], ['Revision', s.revision], ['Content captured at', `${new Date(s.capturedAt).toISOString().replace('T', ' ').slice(0, 16)} UTC`]])}
    <h2>Annual monitoring results</h2>
    ${kv([['Total CO₂eq emissions [m tonnes]', n(s.total)],
      ...(a ? [['Total fuel consumption [m tonnes]', n(a.fuelConsumption)], ['Distance travelled [n miles]', n(a.distanceNm)], ['Time spent at sea [hours]', n(a.seaHours)],
        ['Voyages and port calls included', a.sourceVoyages]] : []),
      ['Voyages and port calls in this report', voyages.length]])}
    <h2>Emissions per voyage and port call</h2>
    ${voyages.length ? `<table><thead><tr><th>Departure port</th><th>Departure (ATD)</th><th>Arrival port</th><th>Arrival (ATA)</th><th>Category</th><th>Fuel</th>
        <th>Distance [n miles]</th><th>CO₂eq [m tonnes]</th></tr></thead><tbody>${voyages.map(v => `<tr><td>${esc(v.departurePort)}</td><td>${esc(dt(v.departure, v.departureTime))}</td>
        <td>${esc(v.arrivalPort)}</td><td>${esc(dt(v.arrival, v.arrivalTime))}</td><td>${esc(v.category)}</td><td>${esc(v.fuel)}</td><td>${n(v.distanceNm, 0)}</td><td>${n(v.co2eq)}</td></tr>`).join('')}
        <tr><th colspan="7">Total</th><th>${n(voyages.reduce((t, v) => t + (+v.co2eq || 0), 0))}</th></tr></tbody></table>` : '<p>No records.</p>'}
    <h2>Measuring equipment</h2>${rowsOf(s.equipment)}<h2>Emission sources</h2>${rowsOf(s.sources)}`;
  htmlPdf(html, `${feu ? 'FuelEU Report' : 'Emission Report'} ${s.ship?.name || ''} ${s.period} — version ${version}`,
    `emission_report_${s.ship?.imo || ''}_${s.period}_${/^current/.test(String(version)) ? 'current' : 'v' + version}`);
}
const erDetailPairs = items => `<dl class="er-detail-pairs">${items.map(([label, value, html]) =>
  `<div><dt>${esc(label)}</dt><dd>${value == null || value === '' ? '—' : html ? value : esc(value)}</dd></div>`).join('')}</dl>`;
const erDetailEmpty = message => `<p class="er-detail-empty">${esc(message)}</p>`;
const erDetailStatus = status => ER_DETAIL_STATUS[status] || status;
// THETIS: "Deadline to submit ER to Administering Authority  115 days" (kalan gün)
const erDaysLeft = iso => {
  if (!iso) return '';
  const d = new Date(String(iso).slice(0, 10) + 'T00:00:00'), t = new Date(); t.setHours(0, 0, 0, 0);
  // B7: süresi geçen rapor "0 days" değil, gecikme gün sayısıyla gösterilir
  const days = Math.round((d - t) / 86400000);
  return days >= 0 ? `${days} days` : `Overdue by ${-days} days`;
};
// B7: EU MRV (2023/957 değişikliği) — 2024 dönemi ve sonrası doğrulanmış ER 31 Mart'a kadar; öncesi 30 Nisan
const erCommissionDeadline = period => `${+period + 1}-${+period >= 2024 ? '03-31' : '04-30'}`;
// ER'deki gemi bilgileri ↔ gemi sayfası (THETIS uyarısı, × ile kapatılır)
function erParticularsWarning(report, ship) {
  if (!ship) return '';
  const sys = shipParticulars(ship), norm = v => String(v ?? '').trim().toLowerCase();
  const diff = [['Name', report.shipName, sys.ship.name], ['Ship type', report.shipType, sys.ship.type],
    ['Flag state/Registry', report.flag, sys.ship.flag]]
    .filter(([, a, b]) => norm(a) && norm(b) && norm(a) !== norm(b)).map(([k]) => k);
  return diff.length ? `The following ship particulars are different from those recorded in the Ship page: [${diff.join(', ')}]` : '';
}
// THETIS "Company deletes" (Draft / Under Revision) — onay penceresi
function openErDelete(report, after) {
  const w = modal('Delete', `<div class="annual-fill-message"><span class="annual-fill-icon" aria-hidden="true">!</span>
    <p>The ${report.regime === 'FuelEu' ? 'FuelEU Report' : 'MRV Emission Report'} for reporting period ${esc(report.period)} will be deleted. Do you want to continue?</p>
    <p class="er-create-error" id="erDelErr" role="alert" hidden></p></div>`,
    '<button type="button" class="btn" id="erDelYes">Confirm</button><button type="button" class="btn" id="erDelNo">Cancel</button>', { className: 'annual-fill-dialog' });
  $('#erDelNo', w.el).onclick = w.close;
  $('#erDelYes', w.el).onclick = async () => {
    const b = $('#erDelYes', w.el); b.disabled = true;
    try { await api.deleteReport(report.id); w.close(); await after(); }
    catch (e) { const er = $('#erDelErr', w.el); er.textContent = (e && e.message) || 'The emission report could not be deleted.'; er.hidden = false; b.disabled = false; }
  };
}

// H33: olay notundaki gerekçe/yanıt (belge sürümü notunda üçüncü alan; teknik kayıt notları gösterilmez)
function erEventComment(e) {
  const n = String(e.note || '');
  if (!n || e.rejected) return '';
  if (n.startsWith(ER_DOCV)) return (n.split('|')[2] || '').trim();
  return ['DuzeltmeIste', 'OlumsuzSonucla', 'Dogrula', 'EkBilgiIste', 'EkBilgiYanitla', 'KararOncesiDuzeltmeIste', 'IdariKararVer'].includes(e.trigger) ? n : '';
}
function erDetailHistory(events) {
  if (!events?.length) return erDetailEmpty('No events recorded.');
  return `<div class="tablewrap er-detail-history"><table class="calc">
    <thead><tr><th scope="col">Date</th><th scope="col">Action</th><th scope="col">Status</th>
      <th scope="col">Revision</th><th scope="col">Organisation</th><th scope="col">Comments</th></tr></thead>
    <tbody>${events.map(event => `<tr>
      <td class="l">${esc(event.at ? mpTime(event.at) : '—')}</td>
      <td class="l">${esc(ER_TRIG_TR[event.trigger] || event.trigger)}${event.rejected ? ' (rejected)' : ''}</td>
      <td class="l">${esc(erDetailStatus(event.from))} → ${esc(erDetailStatus(event.to))}</td>
      <td>${esc(event.revisionAfter)}</td><td class="l">${esc(event.actorOrgName || '—')}</td>
      <td class="l">${esc(erEventComment(event))}</td>
    </tr>`).join('')}</tbody></table></div>`;
}

const ER_RESULTS_SUBTABS = [['emissions', 'Emissions'], ['figures', 'Figures'], ['factors', 'Emission Factors'], ['totals', 'Totals'], ['distance', 'Distance, time<br>and transport work'], ['efficiency', 'Energy<br>Efficiency'], ['voluntary', 'Voluntary<br>Reporting']];
let erResultsSub = 'emissions';
let erTotalsRegime = 'mrv';
let erFlashNext = false;
// "Generate ER document version" işaretlenerek yapılan gönderimler olay notunda bu işaretle saklanır (backend'de kalıcı)
const ER_DOCV = 'ER document version generated';
const erDateTime = iso => {
  if (!iso) return '';
  const d = new Date(iso), p = n => String(n).padStart(2, '0');
  return `${p(d.getDate())}-${p(d.getMonth() + 1)}-${d.getFullYear()}<br>${p(d.getHours())}:${p(d.getMinutes())}`;
};
const erLoading = () => {
  const el = document.createElement('div');
  el.className = 'er-loading';
  el.innerHTML = '<div class="er-loading-box" role="status"><span class="er-spin"></span>Loading…</div>';
  document.body.appendChild(el);
  return el;
};
const erFlashStatus = root => {
  const dt = [...root.querySelectorAll('.er-detail-summary dt')].find(d => /ER status$/.test(originalText(d).trim()));
  const box = dt && dt.parentElement;
  if (!box) return;
  box.classList.add('er-flash');
  setTimeout(() => box.classList.remove('er-flash'), 2500);
};
const erVolGet = id => { try { return JSON.parse(localStorage.getItem('erVol:' + id) || '{}'); } catch (e) { return {}; } };
const erVolSet = (id, v) => { try { localStorage.setItem('erVol:' + id, JSON.stringify(v)); } catch (e) { /* depolama yoksa yok say */ } };
/* ===================== FuelEU Report (THETIS "FEU RP") ===================== */
// FuelEU (AB) 2023/1805 Ek II varsayılanları: LCV [MJ/g], WtT [gCO2eq/MJ]. Biyo/RFNBO yakıtlarda WtT = e − Cf,CO2/LCV (biyojenik kredi).
const FEU_EF = {
  HFO: { label: 'Heavy fuel oil (HFO)', lcv: 0.0405, wtt: 13.5 }, LFO: { label: 'Light fuel oil (LFO)', lcv: 0.041, wtt: 13.2 },
  MDO: { label: 'Gas oil (MGO)', lcv: 0.0427, wtt: 14.4 }, LNG: { label: 'Liquefied natural gas (LNG)', lcv: 0.0491, wtt: 18.5 },
  LPGb: { label: 'LPG Butane (LPG_B)', lcv: 0.046, wtt: 7.8 }, LPGp: { label: 'LPG Propane (LPG_P)', lcv: 0.046, wtt: 7.8 },
  Methanol: { label: 'Methanol (METHANOL)', lcv: 0.0199, wtt: 31.3 },
  HVO: { label: 'HVO (HVO)', lcv: 0.044, bio: true }, BioLNG: { label: 'BIO LNG (BIO_LNG)', lcv: 0.05, bio: true },
  Biodiesel: { label: 'BIO DIESEL (BIO_DIESEL)', lcv: 0.037, bio: true },
  eLNG: { label: 'E LNG (E_LNG)', lcv: 0.0491, bio: true, rfnbo: true }, ediesel: { label: 'E DIESEL (E_DIESEL)', lcv: 0.0427, bio: true, rfnbo: true },
};
const FEU_BIO_E = 14.9;                 // biyoyakıt varsayılan WtW (gCO2eq/MJ)
const FEU_GWP = { ch4: 25, n2o: 298 };  // FuelEU GWP100
const FEU_SCOPE = { 'EU–EU': 1, 'EU→non-EU': 0.5, 'non-EU→EU': 0.5, 'Within port': 1, 'Out of scope': 0 };
// TtW faktörleri satırın hesaplandığı kural sürümünden (sunucu); LCV ve WtT FuelEU Ek II değerleri
const feuFactor = (key, factors) => {
  const b = factors?.fuels?.[key] || {}, f = FEU_EF[key] || {};
  const lcv = f.lcv || 0.0427;
  return { label: f.label || b.label || FUEL_TYPES[key]?.label || key, lcv, co2: b.co2 ?? '', ch4: b.ch4 ?? '', n2o: b.n2o ?? '', rfnbo: Boolean(f.rfnbo),
    wtt: +(f.bio ? FEU_BIO_E - (+b.co2 || 0) / lcv : f.wtt ?? 14.4).toFixed(2) };
};
const feuShort = label => String(label).replace(/\s*\([^)]*\)$/, '');
const feuTarget = y => 91.16 * (1 - (y >= 2050 ? 0.8 : y >= 2045 ? 0.62 : y >= 2040 ? 0.31 : y >= 2035 ? 0.145 : y >= 2030 ? 0.06 : 0.02));
const feuFwind = r => r >= 0.15 ? 0.95 : r >= 0.1 ? 0.97 : r >= 0.05 ? 0.99 : 1;   // Ek I rüzgâr ödül faktörü (Pwind/Pprop)
// Metan kayması (% yakıt kütlesi): dönemin kural sürümünden; sürüm yüklenemediyse boş
const feuSlip = (machine, params) => { const s = params?.methaneSlip; if (!s) return ''; return s[machine] ?? s[(VOYAGE_EMISSION_CLASSES.find(([a]) => a === machine) || [])[1]] ?? 0; };
const feuNum = (v, d = 2) => v == null || v === '' || !isFinite(v) ? '' : String(+(+v).toFixed(d));
const feuDT = (date, time) => date ? `${String(date).slice(8, 10)}-${String(date).slice(5, 7)}-${String(date).slice(0, 4)}<br>${esc(String(time || '00:00').slice(0, 5))}` : '';
const feuStamp = (date, time) => date ? new Date(`${String(date).slice(0, 10)}T${String(time || '00:00').slice(0, 5)}:00`) : null;
const feuHours = v => { const a = feuStamp(v.departureDate, v.departureTime), b = feuStamp(v.arrivalDate, v.arrivalTime); return a && b ? Math.abs(b - a) / 3.6e6 : 0; };
const FEU_RES_SUBTABS = [['voyages', 'Voyages'], ['ports', 'Port Calls'], ['factors', 'Emission Factors'], ['windice', 'Wind / Ice<br>parameters'],
  ['energy', 'Annual Energy<br>Consumption'], ['totals', 'Totals'], ['figures', 'Figures'], ['distance', 'Distance and time'], ['voluntary', 'Voluntary<br>Reporting']];
let feuResSub = 'voyages';
const FEU_ACTIVITY = { 'EU–EU': 'Intra EEA voyage', 'EU→non-EU': 'EEA Outgoing voyage', 'non-EU→EU': 'EEA Incoming voyage', 'Within port': 'EEA Port call' };
// THETIS Totals: sütunlar [anahtar, başlık, yardım] ve satırlar [anahtar, başlık, yalnız bu sütunlar]
const FEU_TOT_COLS = [
  ['fuelC', 'Fuel<br>amount<br>considered<br>[m tonnes]', 'Fuel amount accounted for in the GHG intensity calculation (fuels with the lowest GHG intensity first, up to the energy in scope)'],
  ['fuel', 'Fuel<br>amount<br>[m tonnes]', 'Fuel amount reported in the voyages and port calls of the reporting period'],
  ['elec', 'Electricity<br>amount<br>[MWh]'],
  ['energyC', 'Energy<br>amount<br>considered<br>[GJ]', 'Energy accounted for in the GHG intensity calculation (energy in scope with ice derogations)'],
  ['energy', 'Energy<br>amount<br>[GJ]', 'Energy of all fuels reported in the voyages and port calls of the reporting period'],
  ['wtt', 'WtT CO<sub>2eq</sub><br>[m tonnes]'], ['ttw', 'TtW CO<sub>2eq</sub><br>[m tonnes]'],
  ['wttI', 'WtT GHG<br>Intensity<br>[gCO<sub>2eq</sub>/MJ]'], ['ttwI', 'TtW GHG<br>Intensity<br>[gCO<sub>2eq</sub>/MJ]'], ['ghgI', 'GHG Intensity<br>[gCO<sub>2eq</sub>/MJ]'],
];
const FEU_TOT_EDIT = ['fuelC', 'fuel', 'elec', 'energyC', 'energy', 'wtt', 'ttw', 'wttI', 'ttwI', 'ghgI'];
const FEU_TOT_DIGITS = { fuelC: 6, fuel: 2, elec: 2, energyC: 2, energy: 2, wtt: 5, ttw: 5, wttI: 2, ttwI: 2, ghgI: 2 };
const FEU_TOT_ROWS = [
  ['total', 'Total'], ['EU–EU', 'From Voyages between ports under a MS jurisdiction'], ['EU→non-EU', 'From Voyages which departed from ports under a MS jurisdiction'],
  ['non-EU→EU', 'From Voyages to ports under a MS jurisdiction'], ['Within port', 'Occurred within ports under a MS jurisdiction'],
  ['or21c', 'Assigned to outermost regions Art. 2.1 (c)'], ['si23p', 'Assigned to Port Calls in national small islands Art. 2.3'],
  ['si23v', 'Assigned to voyages under national small islands Art. 2.3'], ['or24p', 'Assigned to Port Calls in national outermost regions Art. 2.4'],
  ['or24v', 'Assigned to voyages under national outermost regions Art. 2.4'], ['pso25', 'Assigned to transnational PSC/PSO Art. 2.5'],
  ['pso26', 'Assigned to national PSC/PSO Art. 2.6'], ['rfnbo', 'From RFNBO'],
  ['ops', 'Assigned to OPS', ['elec', 'energyC']], ['sse', 'Assigned to SSE', ['elec', 'energyC']], ['zet', 'Assigned to ZET', ['elec', 'energyC']],
  ['iceCond', 'Additional energy due to ice conditions', ['energyC']], ['iceClass', 'Additional energy due to ice class', ['energyC']],
];

// Dönemin sefer + liman kayıtlarından FuelEU yakıt satırları (AEA dışı "Out of scope" hariç). Satırın CO₂ / CH₄ (metan kayması dahil) / N₂O
// miktarları sunucunun hesabından (serverFuelLines); TtW = bu gazların FuelEU GWP'leriyle CO₂e'si / yakıt kütlesi.
function feuLines(calc) {
  return calc.filter(x => x.fuel.category !== 'Out of scope').map(({ voyage: v, fuel: f, result, factors, version }) => {
    const F = feuFactor(f.fuelKey, factors), mass = +f.mass || 0, g = result.mrv;
    const ttwG = mass > 0 ? (g.co2 + g.ch4 * FEU_GWP.ch4 + g.n2o * FEU_GWP.n2o) / mass : 0;   // gCO2eq / g yakıt
    const gj = mass * F.lcv * 1000;
    return { voyage: v, key: f.fuelKey, version, F, mass, gj, gjScope: gj * (FEU_SCOPE[f.category] ?? 1), category: f.category, machine: f.machine || '',
      ice: Boolean(v.iceClass), ttw: ttwG / F.lcv, wtw: F.wtt + ttwG / F.lcv, port: f.category === 'Within port', portActivity: f.portActivity || v.portActivity || '' };
  });
}
// THETIS FuelEU hesabı: kapsam içi enerji − buz muafiyetleri kadar enerji, GHG yoğunluğu en düşük yakıttan başlanarak "considered" sayılır
function feuCalc(lines, content, period) {
  const sum = (a, fn) => a.reduce((s, x) => s + fn(x), 0);
  const d = content.derog || {}, w = content.wind || {};
  const ratio = +w.pprop > 0 ? (+w.pwind || 0) / +w.pprop : null;
  const fwind = d.wind && ratio != null ? feuFwind(ratio) : 1;
  // Ek V buz muafiyeti (yalnız seferler)
  const sea = lines.filter(l => !l.port), seaVoy = [...new Set(sea.map(l => l.voyage))], iceVoy = seaVoy.filter(v => v.iceClass);
  const eTot = sum(sea, l => l.gj), eIce = sum(sea.filter(l => l.ice), l => l.gj);
  const dTot = sum(seaVoy, v => +v.distanceNm || 0), dIce = sum(iceVoy, v => +v.distanceNm || 0);
  const edOpen = dTot - dIce > 0 ? (eTot - eIce) / (dTot - dIce) : 0;
  const addIce = d.sailingIce ? Math.max(0, eIce - edOpen * dIce) : 0;
  const addClass = d.iceClass ? 0.05 * (eTot - addIce) : 0;
  const ice = { eTot, eIce, edOpen, addIce, addClass };
  const portVoy = [...new Set(lines.filter(l => l.port).map(l => l.voyage))];
  const hoursOf = v => +v.seaHours || feuHours(v), anchor = v => /anchorage/i.test(v.portActivity || v.fuels?.[0]?.portActivity || '');
  const time = { dTot, dIce, sea: sum(seaVoy, hoursOf), seaIce: sum(iceVoy, hoursOf),
    quay: sum(portVoy.filter(v => !anchor(v)), feuHours), anch: sum(portVoy.filter(anchor), feuHours) };
  time.berth = time.quay + time.anch;
  // Annual Energy Consumption satırları: yakıt × kaynak × faaliyet × buz
  const groups = new Map();
  for (const l of lines) {
    const k = [l.key, l.version, l.machine, l.category, l.ice].join('|');
    const g = groups.get(k) || { key: l.key, F: l.F, machine: l.machine, category: l.category, activity: FEU_ACTIVITY[l.category] || l.category, ice: l.ice, mass: 0, gj: 0, gjScope: 0, ttwSum: 0 };
    g.mass += l.mass; g.gj += l.gj; g.gjScope += l.gjScope; g.ttwSum += l.ttw * l.gj;
    groups.set(k, g);
  }
  const rows = [...groups.values()].map(g => { const ttw = g.gj ? g.ttwSum / g.gj : 0; return { ...g, ttw, ghg: g.F.wtt + ttw, wtwT: g.gj * (g.F.wtt + ttw) / 1000 }; })
    .sort((a, b) => a.ghg - b.ghg);
  const scopeGJ = sum(rows, r => r.gjScope), considered = Math.max(0, scopeGJ - addIce - addClass);
  let left = considered;
  rows.forEach(r => { r.cons = Math.max(0, Math.min(left, r.gj)); left -= r.cons; r.consT = r.cons * r.ghg / 1000; r.consMass = r.gj ? r.mass * r.cons / r.gj : 0; });
  const agg = rs => ({ fuelC: sum(rs, r => r.consMass), fuel: sum(rs, r => r.mass), elec: 0, energyC: sum(rs, r => r.cons), energy: sum(rs, r => r.gj),
    wtt: sum(rs, r => r.cons * r.F.wtt / 1000), ttw: sum(rs, r => r.cons * r.ttw / 1000) });
  const calc = { total: agg(rows), rfnbo: agg(rows.filter(r => r.F.rfnbo)), ops: { elec: 0, energyC: 0 }, sse: { elec: 0, energyC: 0 }, zet: { elec: 0, energyC: 0 },
    iceCond: { energyC: addIce }, iceClass: { energyC: addClass } };
  for (const c of ['EU–EU', 'EU→non-EU', 'non-EU→EU', 'Within port']) calc[c] = agg(rows.filter(r => r.category === c));
  for (const k of ['or21c', 'si23p', 'si23v', 'or24p', 'or24v', 'pso25', 'pso26']) calc[k] = agg([]);
  // Edit ile girilen değerler (mavi kalın); yoğunluklar etkin değerlerden yeniden hesaplanır
  const ovr = content.totals && typeof content.totals === 'object' ? content.totals : {};
  const eff = {};
  for (const [rk] of FEU_TOT_ROWS) {
    const e = {};
    for (const [k, v] of Object.entries(calc[rk])) { const o = ovr[`${rk}.${k}`]; e[k] = o != null && o !== '' && isFinite(o) ? +o : v; }
    if ('wtt' in e) {
      const den = e.energyC;
      e.wttI = den ? e.wtt * 1000 / den : 0; e.ttwI = den ? e.ttw * 1000 / den : 0; e.ghgI = den ? fwind * (e.wtt + e.ttw) * 1000 / den : 0;
      for (const k of ['wttI', 'ttwI', 'ghgI']) { const o = ovr[`${rk}.${k}`]; if (o != null && o !== '' && isFinite(o)) e[k] = +o; }
    }
    eff[rk] = e;
  }
  const target = feuTarget(period), ghgie = eff.total.ghgI, energyC = eff.total.energyC;
  const cb = (target - ghgie) * energyC / 1000;   // t CO2eq  (gCO2eq/MJ × GJ)
  const penalty = cb < 0 && ghgie > 0 ? (-cb * 1e6) / (ghgie * 41000) * 2400 : 0;
  return { rows, calc, eff, ovr, ice, time, fwind, ratio, scopeGJ, considered, target, ghgie, cb, penalty, consT: sum(rows, r => r.consT) };
}

// Ship, Company and Verifier details — gemi verisinden anlık görüntü
function feuFromShip(ship, report) {
  const p = shipParticulars(ship || { imo: report.imo, name: report.shipName, flag: report.flag, type: report.shipType });
  const name = report.company || ship?.companyName || '';
  const c = cfgCompanies().find(x => x.name === name) || {};
  return {
    ship: { ...p.ship, imo: report.imo, psc: MP_PSC_TYPE[p.ship.type] || p.ship.psc || '' }, owner: { ...p.owner },
    company: { nature: c.nature || 'ISM Company', number: c.number || '', name: c.name || name, ppb: c.ppb || '', address: c.address || '',
      city: c.city || '', country: c.country || '', registration: c.registration || c.country || '' },
    contact: { name: '', title: '', jobTitle: '', address: '', email: '', phone: '', ...(c.contact || {}) },
  };
}
const feuKv = pairs => `<div class="sv-grid">${pairs.map(p => p ? `<span class="k">${p[0]}</span><span class="v" title="${esc(p[2] ? '' : p[1] ?? '')}">${p[2] ? p[1] : esc(p[1] ?? '')}</span>` : '<span></span><span></span>').join('')}</div>`;
function feuShipTabHtml(snap, verifier, canEdit) {
  const s = snap.ship || {}, o = snap.owner || {}, c = snap.company || {}, k = snap.contact || {};
  const btns = sec => `<div class="feu-btns"><button type="button" class="btn" data-feu-edit="${sec}"${canEdit ? '' : ' disabled'}>Edit</button>
    <button type="button" class="btn" data-feu-update="${sec}"${canEdit ? '' : ' disabled'}>Update from ship data</button></div>`;
  return `<div class="ship-verifier feu-scv">
    <div class="sv-title">Ship</div>
    ${feuKv([['IMO', s.imo], ['Name', s.name], ['Flag', flag(s.flag), true], ['Ship Type', s.type], ['Ice Class', s.ice], ['Port of registry', s.registry],
      ['PSC Ship Type', s.psc || MP_PSC_TYPE[s.type] || ''], ['Technical efficiency', mpEffText(s)], ['Home port', s.home]])}
    <div class="sv-title">Ship Owner</div>
    ${feuKv([['Number', o.number], ['Name', o.name], ['Principal place of business', o.ppb], ['Address', o.address], ['City', o.city], ['Country', o.country]])}
    ${btns('ship')}
    <div class="sv-title">FuelEU Company</div>
    ${feuKv([['Nature', c.nature], null, null, ['Number', c.number], ['Name', c.name], ['Principal place of business', c.ppb],
      ['Address', c.address], ['City', c.city], ['Country', c.country], ['Country of registration', c.registration], null, null])}
    <div class="sv-title">Contact Person</div>
    ${feuKv([['Name', k.name], ['Title', k.title], ['Job Title', k.jobTitle], ['Address', k.address], ['Email', k.email], ['Telephone', k.phone]])}
    ${btns('company')}
    <div class="sv-title">FuelEU Verifier</div>
    ${svGrid(verifier)}
  </div>`;
}
function openFeuCompanyDialog(snap, onSave, title = 'FuelEU Company') {
  const c = { ...(snap.company || {}) }, k = { ...(snap.contact || {}) };
  const row = (id, label, v, req) => `<label class="k" for="${id}">${label}${req ? ' *' : ''}</label><input id="${id}" value="${esc(v ?? '')}" maxlength="200">`;
  const w = modal(title, `<div class="mp-subtabs" role="tablist">
      <button type="button" class="active" data-st="c">Company</button><button type="button" data-st="p">Contact Person</button></div>
    <form id="feuCoForm" class="mp-ship-form" novalidate>
      <div class="mp-ship-pane" data-pane="c">
        <label class="k" for="fcNature">Nature *</label><select id="fcNature">${['ISM Company', 'Shipowner', 'ISM Company, Shipowner'].map(n => `<option${n === c.nature ? ' selected' : ''}>${n}</option>`).join('')}</select>
        ${row('fcNumber', 'Number', c.number)}${row('fcName', 'Name', c.name, true)}${row('fcPpb', 'Principal place of business', c.ppb)}
        ${row('fcAddress', 'Address', c.address)}${row('fcCity', 'City', c.city)}${row('fcCountry', 'Country', c.country)}${row('fcReg', 'Country of registration', c.registration)}
      </div>
      <div class="mp-ship-pane" data-pane="p" hidden>
        ${row('fpName', 'Name', k.name)}${row('fpTitle', 'Title', k.title)}${row('fpJob', 'Job Title', k.jobTitle)}
        ${row('fpAddress', 'Address', k.address)}${row('fpEmail', 'Email', k.email)}${row('fpPhone', 'Telephone', k.phone)}
      </div>
      <p class="er-create-error" id="fcErr" role="alert" hidden></p>
    </form>`,
    '<button type="submit" form="feuCoForm" class="btn" id="fcSave">Save</button><button type="button" class="btn" id="fcClose">Close</button>',
    { className: 'mp-ship-dialog' });
  const q = s => $(s, w.el), v = id => q(id).value.trim();
  q('#fcClose').onclick = w.close;
  w.el.querySelectorAll('[data-st]').forEach(b => b.onclick = () => {
    w.el.querySelectorAll('[data-st]').forEach(x => x.classList.toggle('active', x === b));
    w.el.querySelectorAll('[data-pane]').forEach(p => { p.hidden = p.dataset.pane !== b.dataset.st; });
  });
  q('#feuCoForm').onsubmit = async e => {
    e.preventDefault();
    const err = q('#fcErr');
    if (!v('#fcName')) { err.textContent = 'Please fill in the mandatory fields: Name.'; err.hidden = false; return; }
    q('#fcSave').disabled = true;
    try {
      await onSave({ company: { nature: v('#fcNature'), number: v('#fcNumber'), name: v('#fcName'), ppb: v('#fcPpb'), address: v('#fcAddress'),
        city: v('#fcCity'), country: v('#fcCountry'), registration: v('#fcReg') },
        contact: { name: v('#fpName'), title: v('#fpTitle'), jobTitle: v('#fpJob'), address: v('#fpAddress'), email: v('#fpEmail'), phone: v('#fpPhone') } });
      w.close();
    } catch (ex) { q('#fcSave').disabled = false; err.textContent = (ex && ex.message) || 'Could not save.'; err.hidden = false; }
  };
}

// Fuel Consumers (FEU MP'den yüklenir; satır işlemi yalnız View)
function feuConsumersHtml(items, canEdit) {
  const rows = [...items].sort((a, b) => String(a.number).localeCompare(String(b.number), undefined, { numeric: true })).map(r => `<tr>
      <td class="act"><button type="button" class="actbtn split" data-feu-cons="${esc(r.id)}">Actions<i></i></button></td>
      <td>${esc(r.number)}</td><td title="${esc(r.identification || r.name || '')}">${r.sourceType ? `${esc(r.sourceType)}<br>(${esc(r.identification || r.name || '')})` : esc(r.identification || r.name || '')}</td>
      <td>${esc(r.sourceClass)}</td><td>${lines(r.fuelTypes)}</td><td class="ell" title="${esc(r.monitoringMethod)}">${esc(r.monitoringMethod)}</td>
      <td>${lines(r.equipmentDescription)}</td><td>${esc(r.uncertainty)}</td></tr>`).join('');
  return `<div class="er-res"><table class="grid compact feu-cons">
      <colgroup><col class="c-act"><col style="width:7%"><col style="width:12%"><col style="width:16%"><col style="width:24%"><col style="width:13%"><col style="width:12%"><col style="width:9%"></colgroup>
      <thead><tr><th class="nosort"></th><th class="nosort">Number <span class="arrow">↑</span></th><th class="nosort">Identification</th><th class="nosort">Emission Source Class</th>
        <th class="nosort">Slip Defined by user<br>Potential fuel types to be used | Legal Framework</th><th class="nosort">Monitoring method</th>
        <th class="nosort">Measuring<br>equipment description</th><th class="nosort">Level of<br>uncertainty +/- [%]</th></tr></thead>
      <tbody>${rows || '<tr><td colspan="8" class="none">No records found!</td></tr>'}</tbody></table></div>
    <div class="er-res"><button type="button" class="btn" data-feu-load${canEdit ? '' : ' disabled'}>Load table from FEU MP</button></div>`;
}
function openFeuConsumerView(r, params) {
  const fuels = String(r.fuelTypes || '').split('\n').map(x => x.split('|')[0].trim()).filter(Boolean)
    .map(x => esc(feuShort(x))).join('<br>');
  const unc = [r.uncertaintyBasis, r.uncertainty !== '' && r.uncertainty != null ? `+/- ${r.uncertainty}%` : ''].filter(Boolean).join(' ');
  const pair = (k, v, html) => `<span class="k">${k}</span><span class="v">${html ? v : esc(v ?? '')}</span>`;
  const w = modal('Fuel consumer', `<div class="feu-view">
      ${pair('Type', r.sourceType)}${pair('Name', r.name || r.identification)}${pair('Emission Source Class', r.sourceClass)}
      ${pair('Identification number', r.identificationNumber)}${pair('Rating power [kW]', r.ratingPower)}
      ${pair('Specific fuel oil consumption [g / kW h]', r.sfoc)}${pair('Year of installation', r.installYear)}
      ${pair('Other technical description of fuel consumer', r.technicalDescription)}
      <span class="k gap">Potential fuel types to be used</span><span class="v gap feu-fuels"><span>${fuels}</span>
        <button type="button" class="btn" data-feu-slip>Slippage</button></span>
      ${pair('Monitoring method', r.monitoringMethod)}${pair('Measuring equipment', r.equipmentDescription)}
      ${pair('Level of uncertainty associated with fuel monitoring', unc)}</div>`,
    '<span></span><button type="button" class="btn" data-feu-close>Close</button>', { className: 'mp-xml-dialog feu-view-dialog' });
  $('[data-feu-close]', w.el).onclick = w.close;
  $('[data-feu-slip]', w.el).onclick = () => {
    const slip = feuSlip(r.sourceClass, params);
    const list = String(r.fuelTypes || '').split('\n').map(x => x.split('|')[0].trim()).filter(Boolean);
    const s = modal('Slippage', `<table class="grid compact"><thead><tr><th class="nosort">Fuel type</th><th class="nosort">C<sub>slip</sub> [% of fuel mass]</th></tr></thead>
        <tbody>${list.map(x => `<tr><td>${esc(feuShort(x))}</td><td>${/LNG|natural gas/i.test(x) ? slip : ''}</td></tr>`).join('') || '<tr><td colspan="2" class="none">No records found!</td></tr>'}</tbody></table>`,
      '<span></span><button type="button" class="btn" data-feu-sclose>Close</button>', { stacked: true, className: 'mp-xml-dialog feu-view-dialog' });
    $('[data-feu-sclose]', s.el).onclick = s.close;
  };
}

// Annual monitoring results
function feuResultsHtml(ctx) {
  const { voyages, lines: L, res, content, canEdit, period } = ctx;
  const sub = FEU_RES_SUBTABS.some(([k]) => k === feuResSub) ? feuResSub : 'voyages';
  const bar = `<div class="subtabs er-sub feu-sub">${FEU_RES_SUBTABS.map(([k, l]) => `<button type="button" data-feu-sub="${k}"${k === sub ? ' class="active"' : ''}>${l}</button>`).join('')}</div>`;
  const pager = n => `<div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a>
    <span class="right">${n ? `Displaying 1 - ${n} of ${n}` : 'No data to display'}</span></div>`;
  const fuelList = v => (v.fuels || []).map(f => `${esc(feuShort(feuFactor(f.fuelKey).label))} - ${feuNum(f.mass)}`).join('<br>');
  const none = n => `<tr><td colspan="${n}" class="none">No records found!</td></tr>`;
  const check = '<span class="feu-check" aria-label="Yes">✔</span>';
  let body = '';
  if (sub === 'voyages') {
    const rows = voyages.filter(v => !isPortEmission(v)).sort((a, b) => (feuStamp(a.arrivalDate, a.arrivalTime) || 0) - (feuStamp(b.arrivalDate, b.arrivalTime) || 0));
    const eea = (v, set) => { const cat = (v.fuels || []).map(f => f.category).find(c => c !== 'Within port') || ''; return set.has(cat) ? 'EEA' : 'non-EEA'; };
    body = `<div class="er-res"><table class="grid compact feu-tbl">
        <thead><tr><th class="nosort" colspan="2">Departure</th><th class="nosort" colspan="2">Arrival</th><th class="nosort" rowspan="2">Distance</th>
          <th class="nosort" rowspan="2">Through<br>Ice</th><th class="nosort" rowspan="2">Fuel amount<br>[m tonnes]</th><th class="nosort" rowspan="2">SSE<br>[GWh]</th><th class="nosort" rowspan="2">Differentiating<br>criteria</th></tr>
          <tr><th class="nosort">Port / Position</th><th class="nosort">ATD / From Date</th><th class="nosort">Port / Position</th><th class="nosort">ATA / To Date <span class="arrow">↑</span></th></tr></thead>
        <tbody>${rows.map(v => `<tr><td>${esc(v.departurePort)} (${eea(v, EEA_DEP_CATS)})</td><td>${feuDT(v.departureDate, v.departureTime)}</td>
          <td>${esc(v.arrivalPort)} (${eea(v, EEA_ARR_CATS)})</td><td>${feuDT(v.arrivalDate, v.arrivalTime)}</td><td>${feuNum(v.distanceNm)}</td>
          <td>${v.iceClass ? check : ''}</td><td>${fuelList(v)}</td><td></td><td></td></tr>`).join('') || none(9)}</tbody></table>${pager(rows.length)}</div>`;
  } else if (sub === 'ports') {
    const rows = voyages.filter(isPortEmission).sort((a, b) => (feuStamp(a.departureDate, a.departureTime) || 0) - (feuStamp(b.departureDate, b.departureTime) || 0));
    body = `<div class="er-res"><table class="grid compact feu-tbl">
        <thead><tr><th class="nosort">Port</th><th class="nosort">ATA / From Date</th><th class="nosort">ATD / To Date <span class="arrow">↑</span></th><th class="nosort">Time at Berth</th>
          <th class="nosort">Fuel amount<br>[m tonnes]</th><th class="nosort">SSE / ZET<br>[GWh]</th><th class="nosort">Differentiating criteria</th></tr></thead>
        <tbody>${rows.map(v => `<tr><td>${esc(v.arrivalPort || v.departurePort)}</td><td>${feuDT(v.arrivalDate, v.arrivalTime)}</td><td>${feuDT(v.departureDate, v.departureTime)}</td>
          <td>${esc(v.portActivity || v.fuels?.[0]?.portActivity || 'At berth')} - ${feuNum(feuHours(v))}</td>
          <td>${fuelList(v)}</td><td></td><td></td></tr>`).join('') || none(7)}</tbody></table>${pager(rows.length)}</div>`;
  } else if (sub === 'factors') {
    // yakıt × kural sürümü (dönem içinde sürüm değiştiyse iki satır grubu, sürümüyle)
    const byFuel = new Map();
    L.forEach(l => { const k = `${l.key}|${l.version}`, g = byFuel.get(k) || { F: l.F, version: l.version, mass: 0 }; g.mass += l.mass; byFuel.set(k, g); });
    const many = new Set(L.map(l => l.version)).size > 1;
    const rows = [...byFuel.values()].sort((a, b) => a.F.label.localeCompare(b.F.label) || a.version.localeCompare(b.version)).flatMap(({ F, mass: m, version }) =>
      [['TTW CH<sub>4</sub>', F.ch4], ['TTW CO<sub>2</sub>', F.co2], ['TTW N<sub>2</sub>O', F.n2o], ['WTT', F.wtt]]
        .map(([t, v]) => `<tr><td>${esc(F.label)}</td><td>${feuNum(m)}</td><td>${F.lcv}</td><td>${t}</td><td>Default${many ? ` (${esc(version)})` : ''}</td><td>${v}</td></tr>`)).join('');
    body = `<div class="er-res"><table class="grid compact feu-tbl">
        <thead><tr><th class="nosort">Fuel Type</th><th class="nosort">Fuel amount<br>[m tonnes]</th><th class="nosort">LCV [MJ/g]</th><th class="nosort">EF Type</th><th class="nosort">Emission factors</th><th class="nosort">EF Value [gGHG/gFuel]</th></tr></thead>
        <tbody>${rows || none(6)}</tbody></table></div>`;
  } else if (sub === 'windice') {
    const d = content.derog || {}, w = content.wind || {}, ice = res.ice;
    body = `<div class="er-res"><table class="grid compact feu-kv">
          <thead><tr><th class="nosort">Ice/Wind derogations</th><th class="nosort">Applied</th></tr></thead>
          <tbody><tr><td>Benefit from the Ice Class (FuelEU Annex V)</td><td>${d.iceClass ? check : ''}</td></tr>
            <tr><td>Benefit from sailing in ice (FuelEU Annex V)</td><td>${d.sailingIce ? check : ''}</td></tr>
            <tr><td>Benefit from wind factor (FuelEU Annex I)</td><td>${d.wind ? check : ''}</td></tr></tbody></table>
        <button type="button" class="btn feu-edit" data-feu-derog${canEdit ? '' : ' disabled'}>Edit</button></div>
      <div class="er-res"><table class="grid compact feu-kv feu-wind">
          <thead><tr><th class="nosort">P<sub>wind</sub> [KW]</th><th class="nosort">P<sub>prop</sub> [KW]</th><th class="nosort">P<sub>wind</sub>/P<sub>prop</sub></th><th class="nosort">f<sub>wind</sub></th></tr></thead>
          <tbody><tr><td>${feuNum(w.pwind)}</td><td>${feuNum(w.pprop)}</td><td>${res.ratio == null ? '' : feuNum(res.ratio, 2)}</td><td>${res.ratio == null ? '' : feuFwind(res.ratio)}</td></tr></tbody></table>
        <button type="button" class="btn feu-edit" data-feu-wind${canEdit ? '' : ' disabled'}>Edit</button></div>
      <div class="er-res"><table class="grid compact feu-kv feu-param">
          <thead><tr><th class="nosort">Parameters to calculate ice derogations</th><th class="nosort">Value</th></tr></thead>
          <tbody>${[['Evoyages Total', ice.eTot, 'GJ'], ['Evoyages ice conditions', ice.eIce, 'GJ'], ['E/D open water', ice.edOpen, 'GJ/n mile'],
            ['Eadditional due to ice conditions', ice.addIce, 'GJ'], ['Eadditional due to ice class', ice.addClass, 'GJ']]
            .map(([k, v, u]) => `<tr><td>${k}</td><td>${feuNum(v)}&nbsp; ${u}</td></tr>`).join('')}</tbody></table></div>`;
  } else if (sub === 'energy') {
    const company = esc(ctx.company || '');
    const cut = (v, n = 9) => { const t = String(v ?? ''); return t.length > n ? `<span title="${esc(t)}">${esc(t.slice(0, n))}...</span>` : esc(t); };
    const rows = res.rows.map(r => `<tr><td>${cut(feuShort(r.F.label))}</td><td>${esc(r.machine)}</td><td>${esc(r.activity)}</td><td>${r.ice ? check : ''}</td><td></td>
        <td>${feuNum(r.gj)}</td><td>${feuNum(r.gjScope)}</td><td>${feuNum(r.wtwT, 5)}</td><td>${r.F.lcv}</td><td>${r.F.wtt}</td><td>Default</td>
        <td>${feuNum(r.ghg)}</td><td>${feuNum(r.cons)}</td><td>${feuNum(r.consT, 5)}</td><td>${company}</td></tr>`).join('');
    const stack = items => items.map(([k, v]) => `<div class="feu-sum"><span>${k}</span><b>${v}</b></div>`).join('');
    body = `<div class="er-res"><table class="grid compact feu-tbl feu-aec">
        <thead><tr><th class="nosort">Fuel or<br>Energy<br>Type</th><th class="nosort">Emission Source</th><th class="nosort">Activity</th><th class="nosort">Through<br>Ice</th>
          <th class="nosort">Differenti...<br>Criteria</th><th class="nosort">Amount<br>[GJ]</th><th class="nosort">Amount of Energy in Scope FEU<br>[GJ]</th>
          <th class="nosort">WtW<br>CO<sub>2</sub>eq<br>emissions<br>[m<br>tonnes]</th><th class="nosort">LCV</th><th class="nosort">WTT<br>Emission<br>Factor</th>
          <th class="nosort">Emission<br>Factors</th><th class="nosort">GHG Int of<br>the<br>fuel/ener...<br>[gCO2eq...</th>
          <th class="nosort">Amount of energy<br>considered for the<br>calculations<br>[GJ]</th><th class="nosort">WtW CO2eq emissions<br>GHG considered for the<br>calculations<br>[m tonnes]</th><th class="nosort">Company</th></tr></thead>
        <tbody>${rows || none(15)}</tbody>
        ${rows ? `<tfoot><tr><td colspan="6"></td><td>${stack([['Amount energy in scope [GJ]', feuNum(res.scopeGJ)], ['E additional ice [GJ]', feuNum(res.ice.addIce + res.ice.addClass)],
          ['Amount energy in scope with ice derogation [GJ]', feuNum(res.considered)]])}</td><td colspan="5"></td>
          <td>${stack([['Amount energy considered [GJ]', feuNum(res.rows.reduce((s, r) => s + r.cons, 0))]])}</td>
          <td>${stack([['CO<sub>2</sub> emissions [m tonnes]', feuNum(res.consT, 5)]])}</td><td></td></tr></tfoot>` : ''}</table></div>`;
  } else if (sub === 'totals') {
    const cell = (rk, k, only) => {
      if (only && !only.includes(k)) return '<td></td>';
      if (rk === 'rfnbo' && k === 'elec') return '<td></td>';
      const v = res.eff[rk]?.[k];
      if (v == null) return '<td></td>';
      const o = FEU_TOT_EDIT.includes(k) && res.ovr[`${rk}.${k}`] != null && res.ovr[`${rk}.${k}`] !== '';
      const t = feuNum(v, FEU_TOT_DIGITS[k]) || '0';
      return `<td>${o ? `<b class="feu-ovr">${t}</b>` : t}</td>`;
    };
    body = `<div class="er-res"><table class="grid compact feu-tbl feu-totals">
        <colgroup><col style="width:33%">${FEU_TOT_COLS.map(() => '<col>').join('')}</colgroup>
        <thead><tr><th class="nosort">Energy consumption</th>${FEU_TOT_COLS.map(([, l, h]) => `<th class="nosort">${l}${h ? ` <span class="feu-help" title="${esc(h)}">?</span>` : ''}</th>`).join('')}</tr></thead>
        <tbody>${FEU_TOT_ROWS.map(([rk, l, only]) => `<tr><td>${esc(l)}</td>${FEU_TOT_COLS.map(([k]) => cell(rk, k, only)).join('')}</tr>`).join('')}</tbody></table>
        <p class="feu-note">Note: Values marked in <b class="feu-ovr">blue bold</b> do not match (or are different from) current calculated values from the respective Ship Port and Voyage emissions</p>
        <button type="button" class="btn feu-edit" data-feu-totals${canEdit ? '' : ' disabled'}>Edit</button></div>`;
  } else if (sub === 'figures') {
    const kind = l => l.port ? (/anchorage/i.test(l.portActivity) ? 'Voyage - At anchorage' : /movement/i.test(l.portActivity) ? 'In Port - Movement' : 'In Port - At berth')
      : l.ice ? 'Voyage - Through ice' : 'Voyage - Regular';
    const fuels = [...new Set(L.map(l => feuShort(l.F.label)))];
    const data = {};
    L.forEach(l => { const f = feuShort(l.F.label), k = kind(l); (data[f] ||= {})[k] = (data[f][k] || 0) + l.mass; });
    body = `<div class="er-res feu-charts">
        ${feuStackChart('Fuel Consumption', '[m tonnes]', 'm tonnes', 'Fuel type', fuels, data)}
        ${feuStackChart('SSE', '[GWh]', 'GWh', 'SSE', [], {})}</div>`;
  } else if (sub === 'distance') {
    const t = res.time;
    const row = (k, v, u, sub = false) => `<tr><td class="${sub ? 'feu-indent' : ''}">${k}</td><td>${feuNum(v)}&nbsp; ${u}</td></tr>`;
    body = `<div class="er-res"><table class="grid compact feu-kv feu-param">
        <thead><tr><th class="nosort">Parameter</th><th class="nosort">Value</th></tr></thead>
        <tbody>${row('Total distance travelled', t.dTot, 'n miles')}${row('Regular navigation', t.dTot - t.dIce, 'n miles', true)}${row('Through ice', t.dIce, 'n miles', true)}
          ${row('Total time spent at sea', t.sea, 'hours')}${row('Regular navigation', t.sea - t.seaIce, 'hours', true)}${row('Through ice', t.seaIce, 'hours', true)}
          ${row('At Anchorage', 0, 'hours')}
          ${row('Total time spent at berth', t.berth, 'hours')}${row('Quayside', t.quay, 'hours', true)}${row('At Anchorage', t.anch, 'hours', true)}</tbody></table></div>`;
  } else {
    const v = content.voluntary || {};
    body = `<div class="er-res er-vol feu-vol">
        <p class="feu-vol-k">Additional information to facilitate the understanding of FuelEU Report:</p>
        <p class="er-vol-v">${esc(v.info || '').replace(/\n/g, '<br>')}</p>
        <button type="button" class="btn" data-feu-vol${canEdit ? '' : ' disabled'}>Edit</button></div>`;
  }
  return bar + body;
}
// THETIS Figures: faaliyete göre yığılmış sütun grafiği (SVG) + sağda açıklama
const FEU_CHART_SERIES = [['Voyage - Regular', '#97bf0d'], ['Voyage - Through ice', '#1f5fa8'], ['Voyage - At anchorage', '#a0153e'],
  ['Voyage - Unspecified', '#f0892b'], ['In Port - At berth', '#f7d23e'], ['In Port - Movement', '#a01a8c']];
function feuStackChart(title, unit, yLabel, xLabel, cats, data) {
  const W = 600, H = 330, L = 62, R = 14, T = 20, B = 58, pw = W - L - R, ph = H - T - B;
  const totals = cats.map(c => FEU_CHART_SERIES.reduce((s, [k]) => s + (data[c]?.[k] || 0), 0));
  const raw = Math.max(0, ...totals);
  let step = 1;
  if (raw > 0) { const p = 10 ** Math.floor(Math.log10(raw / 10)); step = [1, 2, 2.5, 5, 10].map(m => m * p).find(x => raw / x <= 12) || 10 * p; }
  else step = 0.05;
  const max = raw > 0 ? Math.ceil(raw / step) * step || step : 0.5;
  const y = v => T + ph - v / max * ph;
  const ticks = []; for (let v = 0; v <= max + 1e-9; v += step) ticks.push(+v.toFixed(6));
  const bw = cats.length ? Math.min(80, pw / cats.length * 0.45) : 0;
  const bars = cats.map((c, i) => {
    const cx = L + pw * (i + 0.5) / cats.length; let acc = 0;
    return `<line x1="${cx}" x2="${cx}" y1="${T}" y2="${T + ph}" class="g"/>` + FEU_CHART_SERIES.map(([k, col]) => {
      const v = data[c]?.[k] || 0; if (!v) return '';
      const r = `<rect x="${cx - bw / 2}" y="${y(acc + v)}" width="${bw}" height="${Math.max(0.5, y(acc) - y(acc + v))}" fill="${col}"><title>${esc(c)} · ${k}: ${feuNum(v)}</title></rect>`;
      acc += v; return r;
    }).join('') + `<text x="${cx}" y="${T + ph + 16}" text-anchor="middle">${esc(c)}</text>`;
  }).join('');
  return `<figure class="feu-chart"><figcaption><b>${title}</b><br>${unit}</figcaption><div class="feu-chart-body">
      <svg viewBox="0 0 ${W} ${H}" role="img" aria-label="${esc(title)}">
        ${ticks.map(v => `<line x1="${L}" x2="${L + pw}" y1="${y(v)}" y2="${y(v)}" class="g"/><text x="${L - 6}" y="${y(v) + 4}" text-anchor="end">${feuNum(v, 2)}</text>`).join('')}
        <line x1="${L}" x2="${L}" y1="${T}" y2="${T + ph}" class="a"/><line x1="${L}" x2="${L + pw}" y1="${T + ph}" y2="${T + ph}" class="a"/>
        ${bars}
        <text x="16" y="${T + ph / 2}" text-anchor="middle" transform="rotate(-90 16 ${T + ph / 2})" class="t">${yLabel}</text>
        <text x="${L + pw / 2}" y="${H - 10}" text-anchor="middle" class="t">${xLabel}</text>
      </svg>
      <ul class="feu-legend">${FEU_CHART_SERIES.map(([k, c]) => `<li><i style="background:${c}"></i>${k}</li>`).join('')}</ul></div></figure>`;
}

// THETIS Docs: Upload Date ↑ | User | Entity | Type | Reporting Period | File | Description + "Add document"
function feuDocsHtml(docs, canEdit) {
  const rows = [...docs].sort((a, b) => String(a.at).localeCompare(String(b.at))).map((d, i) => `<tr><td>${erDateTime(d.at)}</td><td>${esc(d.user)}</td>
      <td>${esc(d.entity)}</td><td>${esc(d.type)}</td><td>${esc(d.period)}</td><td><a href="#" data-feu-doc="${i}">${esc(d.file)}</a></td><td>${esc(d.description || '')}</td></tr>`).join('');
  return `<div class="er-res"><table class="grid compact feu-tbl">
      <thead><tr><th class="nosort">Upload Date <span class="arrow">↑</span></th><th class="nosort">User</th><th class="nosort">Entity</th><th class="nosort">Type</th>
        <th class="nosort">Reporting Period</th><th class="nosort">File</th><th class="nosort">Description</th></tr></thead>
      <tbody>${rows || '<tr><td colspan="7" class="none">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(docs.length ? 1 : 0, docs.length ? 1 : 0)}<span class="right">${docs.length ? `Displaying 1 - ${docs.length} of ${docs.length}` : 'No data to display'}</span></div></div>
    <div class="er-res"><button type="button" class="btn" data-feu-adddoc${canEdit ? '' : ' disabled'}>Add document</button></div>`;
}
function openFeuAddDocument(period, onSave) {
  const w = modal('Add document', `<form id="feuDocForm" class="feu-form" novalidate>
      <label class="k" for="fdType">Type *</label><select id="fdType"><option>FuelEU Report supporting document</option><option>Other</option></select>
      <label class="k" for="fdFile">File *</label><input type="file" id="fdFile">
      <label class="k" for="fdDesc">Description</label><textarea id="fdDesc" rows="3" maxlength="500"></textarea>
      <p class="er-create-error" id="fdErr" role="alert" hidden></p></form>`,
    '<button type="submit" form="feuDocForm" class="btn" id="fdSave">Save</button><button type="button" class="btn" id="fdClose">Close</button>',
    { className: 'mp-xml-dialog feu-dlg' });
  const q = x => $(x, w.el), err = q('#fdErr');
  q('#fdClose').onclick = w.close;
  q('#feuDocForm').onsubmit = e => {
    e.preventDefault();
    const file = q('#fdFile').files[0];
    if (!file) { err.textContent = 'Please select a file.'; err.hidden = false; return; }
    if (file.size > 1048576) { err.textContent = 'The file must not be larger than 1 MB.'; err.hidden = false; return; }
    const rd = new FileReader();
    rd.onload = async () => {
      q('#fdSave').disabled = true;
      try {
        await onSave({ at: new Date().toISOString(), user: CURRENT_ME?.fullName || CURRENT_ME?.userName || '', entity: 'Company', type: q('#fdType').value,
          period, file: file.name, description: q('#fdDesc').value.trim(), data: rd.result });
        w.close();
      } catch (ex) { q('#fdSave').disabled = false; err.textContent = (ex && ex.message) || 'Could not save.'; err.hidden = false; }
    };
    rd.readAsDataURL(file);
  };
}
// THETIS "Generate FEU RP / ER document version" penceresi
function openGenerateVersion(title, report, versions, onSave) {
  const now = new Date(), p2 = n => String(n).padStart(2, '0');
  const isVer = CURRENT_ME?.workspace === 'Dogrulayici';
  const w = modal(title, `<form id="gvForm" class="feu-form" novalidate>
      <span class="k">Date</span><span>${p2(now.getDate())}-${p2(now.getMonth() + 1)}-${now.getFullYear()} ${p2(now.getHours())}:${p2(now.getMinutes())}</span>
      <span class="k">Version</span><span>${versions + 1}</span>
      <span class="k">Status</span><span>${esc(erDetailStatus(report.status))}</span>
      <span class="k">Responsibility</span><span>${isVer ? 'Verifier' : 'Company'}</span>
      <span class="k">Generated by</span><span>${esc(CURRENT_ME?.fullName || CURRENT_ME?.userName || '')}</span>
      <label class="k" for="gvObs">Observations</label><textarea id="gvObs" rows="3" maxlength="400"></textarea>
      <p class="er-create-error" id="gvErr" role="alert" hidden></p></form>`,
    '<button type="submit" form="gvForm" class="btn" id="gvSave">Save</button><button type="button" class="btn" id="gvClose">Close</button>',
    { className: 'mp-xml-dialog feu-dlg' });
  const q = x => $(x, w.el);
  q('#gvClose').onclick = w.close;
  q('#gvForm').onsubmit = async e => {
    e.preventDefault();
    q('#gvSave').disabled = true;
    try { await onSave(q('#gvObs').value.trim()); w.close(); }
    catch (ex) { q('#gvSave').disabled = false; const er = q('#gvErr'); er.textContent = (ex && ex.message) || 'Could not generate the document version.'; er.hidden = false; }
  };
}
// Totals › Edit: hesaplanan değerler düzeltilebilir; farklı girilen değerler mavi kalın gösterilir, Reset hesaplanana döner
function openFeuTotalsEdit(res, save) {
  const editable = (rk, k, only) => (!only || only.includes(k)) && !(rk === 'rfnbo' && k === 'elec');
  const fmt = (rk, k, src) => feuNum(src[rk]?.[k], FEU_TOT_DIGITS[k]) || '0';
  const calcVal = (rk, k) => {
    if (['wttI', 'ttwI', 'ghgI'].includes(k)) {
      const c = res.calc[rk]; if (!c || !('wtt' in c)) return '';
      const den = c.energyC;
      const v = !den ? 0 : k === 'wttI' ? c.wtt * 1000 / den : k === 'ttwI' ? c.ttw * 1000 / den : res.fwind * (c.wtt + c.ttw) * 1000 / den;
      return feuNum(v, 2) || '0';
    }
    return fmt(rk, k, res.calc);
  };
  const w = modal('Edit Fuel EU Totals', `<div class="feu-totedit"><table class="grid compact feu-tbl">
      <thead><tr><th class="nosort">Energy consumption</th>${FEU_TOT_COLS.map(([, l, h]) => `<th class="nosort">${l}${h ? ` <span class="feu-help" title="${esc(h)}">?</span>` : ''}</th>`).join('')}</tr></thead>
      <tbody>${FEU_TOT_ROWS.map(([rk, l, only]) => `<tr><td>${esc(l)}</td>${FEU_TOT_COLS.map(([k]) => editable(rk, k, only)
        ? `<td><input type="number" step="any" data-tk="${esc(rk)}.${k}" value="${esc(fmt(rk, k, res.eff))}"></td>` : '<td></td>').join('')}</tr>`).join('')}</tbody></table>
      <p class="er-create-error" id="feuTotErr" role="alert" hidden></p></div>`,
    '<span class="feu-foot"><button type="button" class="btn" id="feuTotSave">Save</button><button type="button" class="btn" id="feuTotReset">Reset</button></span><button type="button" class="btn" id="feuTotClose">Close</button>',
    { className: 'mp-xml-dialog feu-totedit-dialog' });
  const q = x => $(x, w.el), err = q('#feuTotErr');
  const key = i => { const t = i.dataset.tk, d = t.lastIndexOf('.'); return [t.slice(0, d), t.slice(d + 1)]; };
  q('#feuTotClose').onclick = w.close;
  q('#feuTotReset').onclick = () => w.el.querySelectorAll('[data-tk]').forEach(i => { const [rk, k] = key(i); i.value = calcVal(rk, k); });
  q('#feuTotSave').onclick = async () => {
    const totals = {};
    for (const i of w.el.querySelectorAll('[data-tk]')) {
      const [rk, k] = key(i);
      if (i.value.trim() !== '' && +i.value !== +calcVal(rk, k)) totals[i.dataset.tk] = +i.value;
    }
    q('#feuTotSave').disabled = q('#feuTotReset').disabled = true;
    try { await save({ totals }); w.close(); }
    catch (e) { q('#feuTotSave').disabled = q('#feuTotReset').disabled = false; err.textContent = (e && e.message) || 'Could not save.'; err.hidden = false; }
  };
}
// Küçük düzenleme pencereleri (Wind / Ice, Voluntary)
function feuFormDialog(title, fields, onSave, extraFoot = '') {
  const w = modal(title, `<form id="feuDlgForm" class="feu-form" novalidate>${fields.map(f => f.type === 'checkbox'
      ? `<label class="feu-chk"><input type="checkbox" data-f="${f.key}"${f.value ? ' checked' : ''}${f.disabled ? ' disabled' : ''}> ${f.label}</label>`
      : f.type === 'textarea'
        ? `<label class="k" for="ff-${f.key}">${f.label}</label><textarea id="ff-${f.key}" data-f="${f.key}" rows="4" maxlength="4000">${esc(f.value ?? '')}</textarea>`
        : `<label class="k" for="ff-${f.key}">${f.label}</label><span class="feu-inp"><input id="ff-${f.key}" data-f="${f.key}" type="number" step="any" min="0" value="${esc(f.value ?? '')}"${f.placeholder ? ` placeholder="${esc(f.placeholder)}"` : ''}>${f.unit ? ` <small>${f.unit}</small>` : ''}</span>`).join('')}
      <p class="er-create-error" id="feuDlgErr" role="alert" hidden></p></form>`,
    `<span><button type="submit" form="feuDlgForm" class="btn" id="feuDlgSave">Save</button>${extraFoot}</span><button type="button" class="btn" id="feuDlgClose">Close</button>`,
    { className: 'mp-xml-dialog feu-dlg' });
  $('#feuDlgClose', w.el).onclick = w.close;
  const read = () => Object.fromEntries([...w.el.querySelectorAll('[data-f]')].map(i => [i.dataset.f, i.type === 'checkbox' ? i.checked : i.value.trim()]));
  $('#feuDlgForm', w.el).onsubmit = async e => {
    e.preventDefault();
    const err = $('#feuDlgErr', w.el);
    $('#feuDlgSave', w.el).disabled = true;
    try { await onSave(read()); w.close(); }
    catch (ex) { $('#feuDlgSave', w.el).disabled = false; err.textContent = (ex && ex.message) || 'Could not save.'; err.hidden = false; }
  };
  return w;
}

async function renderEmissionReportDetail(id, tab) {
  if (![...ER_DETAIL_TABS, ...FEU_DETAIL_TABS].some(([key]) => key === tab)) tab = 'particulars';
  const view = $('#view');
  view.innerHTML = '<section class="detail er-detail" aria-label="Emission report"><p role="status">Loading emission report…</p></section>';
  const detail = $('.er-detail', view);
  let report;
  try {
    report = await api.emissionReport(id);
  } catch (error) {
    if (detail.isConnected) detail.innerHTML = `<a href="${ROLES[state.role]?.home || '#private/myfleet'}">Back</a>
      <p role="alert">${esc(error.message || 'The emission report could not be loaded.')}</p>`;
    return;
  }
  if (!detail.isConnected) return;

  // Annual monitoring results → Emissions: raporun dönemindeki sefer yakıt satırları (backend değişmeden)
  // Sefer yakıt satırlarının emisyonu sunucunun hesabı (her seferin tarihindeki kural sürümü); ekran katsayı tablosu tutmaz
  let erFuelRows = [], erVoyages = [], feuVerifiers = [], erFeuCalc = [], erCalcError = '', feuParams = null;
  let vs = null;
  try { vs = (await api.shipVoyages(report.imo)).voyages || []; } catch (e) { /* yalnız şirket shipVoyages görebilir; diğer roller için boş kalır */ }
  if (vs) {
    // FuelEU: dönemin (kısmi ise From–To aralığının) sefer ve liman kayıtları
    erVoyages = vs.filter(v => {
      const d = String(v.departureDate || v.arrivalDate || '').slice(0, 10);
      return +d.slice(0, 4) === +report.period && (!report.partialFrom || (d >= report.partialFrom && d <= report.partialTo));
    });
    try {
      if (report.regime === 'FuelEu') erFeuCalc = await serverFuelLines(erVoyages, report.period);
      else erFuelRows = (await serverFuelLines(vs.filter(v => +(v.departureDate || '').slice(0, 4) === +report.period), report.period))
        .map(({ fuel: f, result, factors, version }) => ({ report: 'Fuel consumption', fuelKey: f.fuelKey, label: factors?.fuels?.[f.fuelKey]?.label || FUEL_TYPES[f.fuelKey]?.label || f.fuelKey,
          source: f.machine, amount: f.mass, activity: f.category === 'Within port' ? 'In Port - At berth' : 'Voyage', ef: 'Default',
          category: f.category, version, factors, mrv: result.mrv, ets: result.ets, co2: result.mrv.co2, co2e: result.mrv.co2e }));
    } catch (e) { erCalcError = (e && e.message) || 'The emissions could not be calculated.'; }
  }
  if (report.regime === 'FuelEu') {
    try { feuParams = (await api.ruleProfileInForce('Mrv', report.partialTo || `${report.period}-12-31`)).parameters; } catch (e) { /* kayma değerleri boş gösterilir */ }
  }
  // THETIS (şirket değişimi): tam rapor dönemin TÜM yıllık kayıtlarını toplar — MRV iki şirketi, ETS yalnız raporu veren şirketi kapsar
  let erAnnual = [];
  try { erAnnual = ((await api.shipAnnualEmissions(report.imo)).items || []).filter(a => +a.period === +report.period); }
  catch (e) { /* yalnız şirket görebilir */ }
  if (report.regime === 'FuelEu' && CURRENT_ME?.workspace === 'Sirket') {
    try { feuVerifiers = (await api.authorizedVerifiers()).verifiers || []; } catch (e) { /* yalnız şirket */ }
  }
  if (!detail.isConnected) return;

  const ship = SHIPS.find(item => (item._imo || item.imo) === report.imo);
  // doğrulayıcı: gemi sayfasının (salt okunur) Ship sekmesi; şirket: yıllık emisyonlar
  const shipPath = `#private/myfleet/ship/${encodeURIComponent(report.imo)}/edit/${state.role === 'company' ? 'annual' : 'ship'}`;
  const warnText = role0 => role0 === 'company' ? erParticularsWarning(report, ship) : '';
  const warnKey = t => `erMsg:${id}:${t}`;
  const warn = warnText(state.role);
  let warnSeen = false; try { warnSeen = Boolean(warn) && localStorage.getItem(warnKey(warn)) === '1'; } catch (e) { /* yok say */ }
  if (warn && !warnSeen) {
    detail.insertAdjacentHTML('beforebegin', `<div class="cfg-band warn mp-msg-band cfg-band-x er-msg-band"><b>⚠ Warning!</b> ${esc(warn)}<button type="button" class="cfg-band-close" aria-label="Close">×</button></div>`);
    const band = detail.previousElementSibling;
    $('.cfg-band-close', band).onclick = () => { try { localStorage.setItem(warnKey(warn), '1'); } catch (e) { /* yok say */ } band.remove(); };
  }
  const role = state.role;
  const canWrite = role === 'company' && CURRENT_ME && CURRENT_ME.orgRole !== 'SaltOkuyucu';
  const isFeu = report.regime === 'FuelEu';
  const regime = isFeu ? 'FEU' : report.regime?.toUpperCase() || 'MRV';
  const isMrv = regime === 'MRV';
  const tabs = isFeu ? FEU_DETAIL_TABS : ER_DETAIL_TABS;
  if (!tabs.some(([key]) => key === tab)) tab = 'particulars';
  const dmy = iso => iso ? `${String(iso).slice(8, 10)}-${String(iso).slice(5, 7)}-${String(iso).slice(0, 4)}` : '';
  // FuelEU rapor içeriği: kaydedilmemiş bölümler gemi verisinden gelir
  const feuContent = () => report.content || {};
  const feuSnap = () => { const b = feuFromShip(ship, report), c = feuContent(); return { ship: c.ship || b.ship, owner: c.owner || b.owner, company: c.company || b.company, contact: c.contact || b.contact }; };
  const feuCanEdit = () => Boolean(canWrite && report.canEditEquipment);
  const feuRes = () => feuCalc(feuLines(erFeuCalc), feuContent(), +report.period);
  const feuSave = async patch => { const r = await api.saveReportContent(id, { ...feuContent(), ...patch }); report.content = r.content; if (detail.isConnected) draw(); };
  const status = () => erDetailStatus(report.status);
  const flagMarkup = flag(report.flag || ship?.flag);
  const company = report.company || ship?.companyName;
  const verifier = report.verifier || ship?._assignments?.find(assignment => assignment.regime === report.regime)?.verifierName;
  const shipType = report.shipType || ship?.type;
  const shipPairs = [['IMO', report.imo], ['Ship type', shipType], ['Name', report.shipName], ['Flag', flagMarkup, true]];
  const companyPairs = [[report.regime === 'FuelEu' ? 'FEU Company' : 'Company', company], [report.regime === 'FuelEu' ? 'FEU Verifier' : 'Verifier', verifier]];
  const info = (...groups) => `<div class="er-detail-info">${groups.map(erDetailPairs).join('')}</div>`;
  const unit = (value, suffix) => value == null ? '—' : `${num(value)} ${suffix}`;

  function panel() {
    const events = report.events || [];
    if (isFeu) {
      const ok = events.filter(e => !e.rejected);
      const first = ok.find(e => e.trigger === 'Gonder');
      const versions = ok.filter(e => (e.note || '').startsWith(ER_DOCV)).length;
      const at = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
      const rp = report.partialFrom ? `${report.period} (from ${erDM(report.partialFrom)} to ${erDM(report.partialTo)})` : report.period;
      if (tab === 'particulars') return `<div class="er-detail-info er-detail-particulars">
        ${erDetailPairs([['Creation date', fmtDMY(report.createdAt)], ['Reporting period', rp], ['Deadline to submit FEU Report to Verifier', erDaysLeft(`${+report.period + 1}-01-31`)]])}
        ${erDetailPairs([['FEU Report status', status()], ['Version', versions], ['Date of first submission to Verifier', at(first?.at)]])}
      </div>`;
      if (tab === 'ship') return feuShipTabHtml(feuSnap(), feuVerifiers.find(v => v.name === verifier) || (verifier ? { name: verifier } : null), feuCanEdit());
      if (tab === 'consumers') return feuConsumersHtml(report.sources || [], feuCanEdit());
      if (tab === 'results') return (erCalcError ? `<p role="alert" class="er-calc-error">${esc(erCalcError)}</p>` : '') + feuResultsHtml({ voyages: erVoyages, lines: feuLines(erFeuCalc), res: feuRes(), content: feuContent(), canEdit: feuCanEdit(), period: +report.period, company });
      if (tab === 'ghg') return '<div class="feu-icb" data-feu-icb><p role="status">Loading…</p></div>';
      if (tab === 'docs') return feuDocsHtml(feuContent().docs || [], feuCanEdit());
      if (tab === 'noncompliant') return `<div class="er-res"><table class="grid compact feu-tbl">
          <thead><tr><th class="nosort">Port</th><th class="nosort">ATA / From Date</th><th class="nosort">ATD / To Date</th><th class="nosort">Time at Berth</th><th class="nosort">Reason</th></tr></thead>
          <tbody><tr><td colspan="5" class="none">No records found!</td></tr></tbody></table></div>`;
    }
    switch (tab) {
      case 'ship': return info(shipPairs.slice(0, 2), shipPairs.slice(2), companyPairs);
      case 'equipment': return monitoringTableHtml(MEASURING_EQUIPMENT_TABLE, report.equipment || [], report.canEditEquipment, true);
      case 'sources': return monitoringTableHtml(EMISSION_SOURCES_TABLE, report.sources || [], report.canEditEquipment, true);
      case 'results': {
        const sub = ER_RESULTS_SUBTABS.some(([k]) => k === erResultsSub) ? erResultsSub : 'emissions';
        const bar = `<div class="subtabs er-sub">${ER_RESULTS_SUBTABS.map(([k, l]) =>
          `<button type="button" data-er-sub="${k}"${k === sub ? ' class="active"' : ''}>${l}</button>`).join('')}</div>`;
        let content;
        if (sub === 'emissions') {
          const rows = erFuelRows.map(r => `<tr>
            <td>${esc(r.report)}</td><td>${esc(r.label)}</td>
            <td title="${esc(r.source)}">${esc(r.source)}</td><td>${num(r.amount)}</td><td>${esc(r.activity)}</td>
            <td></td><td>${esc(r.ef)}</td><td>${num(r.co2e)}</td></tr>`).join('');
          content = `<div class="er-res tablewrap"><table class="grid">
            <thead><tr><th class="nosort">Report</th><th class="nosort">Fuel Type</th><th class="nosort">Emission source</th><th class="nosort">Amount<br>[m tonnes]</th><th class="nosort">Activity</th><th class="nosort">Differentiating<br>criteria</th><th class="nosort">Emission factors</th><th class="nosort">CO<sub>2eq</sub><br>[m tonnes]</th></tr></thead>
            <tbody>${rows || `<tr><td colspan="8" class="none">${erCalcError ? esc(erCalcError) : 'No records found!'}</td></tr>`}</tbody></table></div>`;
        } else if (sub === 'factors') {
          const plain = v => String(+(+v).toFixed(4));
          // faktörler satırın hesaplandığı kural sürümünden (dönem içinde sürüm değiştiyse sürümüyle ayrı satır)
          const byFuel = new Map();
          erFuelRows.forEach(r => { const k = `${r.fuelKey}|${r.version}`, g = byFuel.get(k) || { ...r, amount: 0 }; g.amount += +r.amount || 0; byFuel.set(k, g); });
          const many = new Set(erFuelRows.map(r => r.version)).size > 1;
          const gases = [['ch4', 'CH<sub>4</sub>'], ['co2', 'CO<sub>2</sub>'], ['n2o', 'N<sub>2</sub>O']];
          const rows = [...byFuel.values()].flatMap(g => gases.map(([gk, gl]) => {
            const ef = g.factors?.fuels?.[g.fuelKey] || {};
            return `<tr><td>${esc(g.label)}</td><td>${plain(g.amount)}</td><td>${gl}</td><td>Default${many ? ` (${esc(g.version)})` : ''}</td><td>${ef[gk] ?? ''}</td></tr>`;
          })).join('');
          content = `<div class="er-res"><table class="grid compact cells">
              <thead><tr><th class="nosort">Fuel Type</th><th class="nosort">Amount<br>[m tonnes]</th><th class="nosort">GHG</th><th class="nosort">Emission factors</th><th class="nosort">EF Value [gGHG/gFuel]</th></tr></thead>
              <tbody>${rows || '<tr><td colspan="5" class="none">No records found!</td></tr>'}</tbody></table></div>
            <div class="er-res"><table class="grid compact">
              <thead><tr><th class="nosort">Reason for EF change</th><th class="nosort">Fuel amount<br>[m tonnes]</th><th class="nosort">GHG</th><th class="nosort">EF Value [gGHG/gFuel]</th></tr></thead>
              <tbody><tr><td colspan="4" class="none">No records found!</td></tr></tbody></table></div>`;
        } else if (sub === 'totals') {
          const reg = erTotalsRegime === 'ets' ? 'ets' : 'mrv';
          const annualRows = erAnnual.flatMap(a => (a.rows || []).map(x => ({ category: x.category, amount: +x.amount || 0, own: !a.readOnly,
            mrv: { ch4: +x.mrvGas?.ch4 || 0, co2: +x.mrvGas?.co2 || 0, n2o: +x.mrvGas?.n2o || 0, co2e: +x.mrv || 0 },
            ets: { ch4: +x.etsGas?.ch4 || 0, co2: +x.etsGas?.co2 || 0, n2o: +x.etsGas?.n2o || 0, co2e: +x.ets || 0 } })));
          const fromAnnual = annualRows.length > 0;
          // sefer satırlarında da MRV / ETS gazları sunucunun hesabı (kapsam, geçiş oranı, CH₄–N₂O yılı, buz: kural sürümünden)
          const base = fromAnnual ? annualRows.filter(r => reg === 'mrv' || r.own) : erFuelRows;
          const val = r => r[reg];
          const sum = rows => rows.reduce((a, r) => { const v = val(r); a.ch4 += v.ch4; a.co2 += v.co2; a.n2o += v.n2o; a.co2e += v.co2e; return a; }, { ch4: 0, co2: 0, n2o: 0, co2e: 0 });
          const by = cat => sum(base.filter(r => r.category === cat));
          const line = (label, t) => `<tr><td class="k">${label}</td><td>${num(t.ch4)}</td><td>${num(t.co2)}</td><td>${num(t.n2o)}</td><td>${num(t.co2e)}</td></tr>`;
          const port = by('Within port');
          const fuelT = base.reduce((s, r) => s + (+r.amount || 0), 0);
          const mrvTotal = erFuelRows.reduce((s, r) => s + (+r.co2e || 0), 0) || +report.total || 0;
          const whole = v => v == null || v === '' ? '' : String(Math.round(+v));
          const dm = d => d ? `${String(d).slice(8, 10)}/${String(d).slice(5, 7)}` : '';
          const annualTable = fromAnnual ? erAnnual.slice().sort((a, b) => String(a.fromDate).localeCompare(String(b.fromDate))).map(a => `<tr>
              <td>${esc(a.period)}<br>(${dm(a.fromDate)} - ${dm(a.toDate)})</td><td>${a.automaticFill === false ? 'Manual' : 'Automatic'}</td>
              <td>${whole(a.distanceNm)}</td><td>${whole(a.seaHours)}</td><td>${num((a.rows || []).reduce((s, x) => s + (+x.mrv || 0), 0))}</td>
              <td>${esc(a.emissionReportStatus ? erDetailStatus(a.emissionReportStatus) : '')}</td><td>${esc(a.company || '')}</td></tr>`).join('')
            : `<tr><td>${esc(report.period)}<br>(01/01 - 31/12)</td><td>Automatic</td><td>${whole(report.distanceNm)}</td><td>${whole(report.seaHours)}</td><td>${num(mrvTotal)}</td><td></td><td>${esc(company || '')}</td></tr>`;
          content = `
            <div class="subtabs er-sub er-sub2">${[['mrv', 'MRV'], ['ets', 'ETS']].map(([k, l]) =>
              `<button type="button" data-er-tot="${k}"${k === reg ? ' class="active"' : ''}>${l}</button>`).join('')}</div>
            <div class="er-res"><table class="grid compact"><colgroup><col style="width:50%"><col style="width:50%"></colgroup>
              <thead><tr><th class="nosort k">Fuel Consumption</th><th class="nosort">m tonnes</th></tr></thead>
              <tbody><tr><td class="k">Total</td><td>${num(fuelT)}</td></tr></tbody></table></div>
            <div class="er-res"><table class="grid compact"><colgroup><col style="width:50%"><col span="4" style="width:12.5%"></colgroup>
              <thead><tr><th class="nosort k">Emissions</th><th class="nosort">CH<sub>4</sub><br>[m tonnes]</th><th class="nosort">CO<sub>2</sub><br>[m tonnes]</th><th class="nosort">N<sub>2</sub>O<br>[m tonnes]</th><th class="nosort">CO<sub>2eq</sub><br>[m tonnes]</th></tr></thead>
              <tbody>
                ${line('Total', sum(base))}
                ${line('From voyages between ports under a MS jurisdiction', by('EU–EU'))}
                ${line('From voyages which departed from ports under a MS jurisdiction', by('EU→non-EU'))}
                ${line('From voyages to ports under a MS jurisdiction', by('non-EU→EU'))}
                ${line('Occurred within ports under a MS jurisdiction at berth', port)}
                ${line('Occurred within ports under a MS jurisdiction', port)}
              </tbody></table></div>
            <p class="er-res er-note">The figures above refer to the reporting period ${esc(report.period)} by aggregating the following Annual record(s):</p>
            <div class="er-res"><table class="grid compact">
              <thead><tr><th class="nosort">Reporting<br>period</th><th class="nosort">Data<br>filling</th><th class="nosort">Distance travelled<br>[n miles]</th><th class="nosort">Time at sea<br>[hours]</th><th class="nosort">CO<sub>2eq</sub> emissions<br>[m tonnes]</th><th class="nosort">Emission report<br>status</th><th class="nosort">Company</th></tr></thead>
              <tbody>${annualTable}</tbody></table></div>`;
        } else if (sub === 'voluntary') {
          const v = report.content?.voluntary || erVolGet(id);
          content = `<div class="er-res er-vol">
              <p class="er-vol-k"><span>Additional information to facilitate the understanding of the reported average operational energy efficiency indicators</span>:</p>
              <p class="er-vol-v">${esc(v.info || '')}</p>
              <p class="er-vol-k"><span>Average density of the cargo transported</span>:</p>
              <p class="er-vol-v">${esc(v.density || '')}</p>
              <button type="button" class="btn dark" data-er-vol-edit${canWrite && report.editable ? '' : ' disabled'}>Edit</button>
            </div>`;
        } else if (sub === 'distance') {
          content = info([['Distance travelled', unit(report.distanceNm, 'n miles')], ['Time at sea', unit(report.seaHours, 'hours')]]);
        } else if (sub === 'efficiency') {
          const dist = +report.distanceNm || 0;
          const tw = +report.transportWork || 0; // cargo·mesafe (varsa)
          const fuelT = +report.fuelConsumption || 0;
          const co2T = erFuelRows.reduce((s, r) => s + (+r.co2 || 0), 0);
          const co2eT = +report.total || erFuelRows.reduce((s, r) => s + (+r.co2e || 0), 0);
          const per = (tonnes, by, factor) => by > 0 ? num(tonnes * factor / by, 2) : '—';
          const kgND = t => per(t, dist, 1000);        // kg / n mile
          const gTW = t => per(t, tw, 1e6);             // g / (m tonnes · n miles)
          content = `<div class="er-res"><table class="grid compact">
              <colgroup><col style="width:60%"><col style="width:40%"></colgroup>
              <thead><tr><th class="nosort">Parameter</th><th class="nosort">Value</th></tr></thead><tbody>
                <tr><td class="k">Fuel consumption per distance</td><td>${kgND(fuelT)}&nbsp; kg / n mile</td></tr>
                <tr><td class="k">Fuel consumption per transport work (mass)</td><td>${gTW(fuelT)}&nbsp; g / m tonnes · n miles</td></tr>
              </tbody></table></div>
            <div class="er-res"><table class="grid compact">
              <colgroup><col style="width:43%"><col style="width:28.5%"><col style="width:28.5%"></colgroup>
              <thead><tr><th class="nosort">Emissions</th><th class="nosort">CO<sub>2</sub></th><th class="nosort">CO<sub>2eq</sub></th></tr></thead><tbody>
                <tr><td class="k">Per distance</td><td>${kgND(co2T)}&nbsp; kg CO<sub>2</sub> / n mile</td><td>${kgND(co2eT)}&nbsp; kg CO<sub>2eq</sub> / n mile</td></tr>
                <tr><td class="k">Per transport work (mass)</td><td>${gTW(co2T)}&nbsp; g CO<sub>2</sub> / m tonnes · n miles</td><td>${gTW(co2eT)}&nbsp; g CO<sub>2eq</sub> / m tonnes · n miles</td></tr>
              </tbody></table></div>`;
        } else {
          content = erDetailEmpty('This section is not implemented yet.');
        }
        return bar + content;
      }
      case 'findings': return '<div class="er-findings" data-er-findings><p role="status">Loading…</p></div>';
      case 'report-revision': {
        const versions = events.filter(e => !e.rejected && (e.note || '').startsWith(ER_DOCV))
          .sort((a, b) => new Date(a.at) - new Date(b.at))
          .map((e, i) => ({ ...e, version: i + 1, user: (e.note.split('|')[1] || '').trim(), obs: (e.note.split('|')[2] || '').trim() }))
          .reverse();
        const entity = t => ({ Sirket: 'Company', Dogrulayici: 'Verifier', YetkiliIdare: 'Administering Authority', SistemYonetimi: 'System' })[t] || t || '';
        const rows = versions.map(v => `<tr>
            <td class="act"><button type="button" class="actbtn split" data-er-ver="${v.version}" data-er-evt="${esc(v.id || '')}" data-er-snap="${v.hasSnapshot ? '1' : ''}">Actions<i></i></button></td>
            <td>${erDateTime(v.at)}</td><td>${v.version}</td><td>${esc(erDetailStatus(v.to))}</td>
            <td>${esc(v.user)}</td><td>${esc(entity(v.actorOrgType))}</td><td>${esc(v.actorOrgName || '')}</td><td>${esc(v.obs)}</td></tr>`).join('');
        // THETIS: şirket ve doğrulayıcı sürüm üretebilir (doğrulayıcı: taslak dışı rapor)
        const canGen = (canWrite && (isFeu || (report.editable ?? ['Taslak', 'DuzeltmeIstendi'].includes(report.status))))
          || (role === 'verifier' && CURRENT_ME?.orgRole !== 'SaltOkuyucu' && report.status !== 'Taslak');
        return `<div class="er-res"><table class="grid compact">
            <colgroup><col class="c-act"><col style="width:10%"><col style="width:8%"><col style="width:15%"><col style="width:14%"><col style="width:14%"><col style="width:14%"><col></colgroup>
            <thead>
              <tr><th class="nosort" rowspan="2"></th><th class="nosort" rowspan="2">Date <span class="arrow">↓</span></th><th class="nosort" rowspan="2">Version</th>
                <th class="nosort" rowspan="2">Status</th><th class="nosort er-grp" colspan="3">Generated by</th><th class="nosort" rowspan="2">Observations</th></tr>
              <tr><th class="nosort">User</th><th class="nosort">Entity</th><th class="nosort">Entity name</th></tr>
            </thead>
            <tbody>${rows || '<tr><td colspan="8" class="none">No records found!</td></tr>'}</tbody></table>
          <div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a>
            <span class="right">${versions.length ? `Displaying 1 - ${versions.length} of ${versions.length}` : 'No data to display'}</span></div></div>
          <div class="er-res"><button type="button" class="btn dark" data-er-genver${canGen ? '' : ' disabled'}>${isFeu ? 'Generate FEU RP document version' : 'Generate ER document version'}</button></div>`;
      }
      case 'verification-revision': return '<div class="er-vr" data-er-vr><p role="status">Loading…</p></div>';
      case 'docs': return erDetailEmpty('No documents available.');
      default: return `<div class="er-detail-info er-detail-particulars">
        ${erDetailPairs([['Creation date', fmtDMY(report.createdAt)], ['Reporting period', report.period]])}
        ${erDetailPairs([[`${regime} Emission report status`, status()],
          ...(isMrv ? [['Deadline to submit ER to Administering Authority', ['IdareyeSunuldu', 'IdariKararVerildi'].includes(report.status) ? 'Submitted' : erDaysLeft(report.commissionDeadline || erCommissionDeadline(report.period))]] : [])])}
      </div>`;
    }
  }

  function draw() {
    const available = new Set(report.availableTriggers || []);
    const infoKey = `er:${report.id}:${report.revision ?? ''}`;
    let infoHidden = null; try { infoHidden = localStorage.getItem('vrNotice:' + infoKey); } catch (e) { /* yok */ }
    const infoBand = role === 'verifier' && report.status === 'Gonderildi' && !infoHidden
      ? `<div class="cfg-band info cfg-band-x er-info-band"><input type="checkbox" class="band-chk" aria-label="Select message"><b>ℹ Info!</b> ${erSubmittedText(report.shipName || ship?.name || '', report)}<button type="button" class="cfg-band-close" data-er-infox aria-label="Close">×</button></div>` : '';
    // B25: rapor oluşturulduktan sonra veri değişti — gönderim sunucuda engellenir; şirket yeniden hesaplatır
    // idare: kendisine sunulmuş rapor şirkette yeni revizyona geçti — yeni içerik ona sunulana kadar görünmez
    const noticeBand = report.notice ? `<div class="cfg-band info er-notice-band"><b>ℹ Info!</b> ${esc(report.notice)}</div>` : '';
    const staleBand = report.stale ? `<div class="cfg-band warn er-stale-band"><b>⚠ Warning!</b> ${esc(report.stale)}${
      role === 'company' && report.editable ? ' <button type="button" class="btn" data-er-recalc>Recalculate report</button>' : ''}</div>` : '';
    detail.innerHTML = `${infoBand}${noticeBand}${staleBand}${preparerBand()}<div class="bar">
      <button type="button" class="btn" data-er-nav="fleet">MyFleet</button>
      <button type="button" class="btn" data-er-nav="ship"${!ship ? ' disabled' : ''}>Ship</button>
      <button type="button" class="btn split" data-er-menu="mp">Monitoring Plan<i></i></button>
      <button type="button" class="btn dark split" data-er-menu="reports">${isFeu ? 'Reports' : 'Emission Report'}<i></i></button>
      <div class="right">
        <button type="button" class="btn split" data-er-menu="download">Download<i></i></button>
        <button type="button" class="btn" data-er-history>Data history</button>
        ${role === 'verifier' ? [['DuzeltmeIste', 'Submit to Company'], ['OlumsuzSonucla', 'Not Compliant'], ['Dogrula', 'Verified as Satisfactory']]
          .map(([t, l]) => `<button type="button" class="btn" data-er-transition="${t}"${available.has(t) ? '' : ' disabled'}>${l}</button>`).join('')
          // H37: idarenin karar adımları rapor ekranında (bayrak devleti yalnız görüntüler)
          : role === 'authority' ? ER_AUTHORITY_ACTIONS.map(([t, l]) => `<button type="button" class="btn" data-er-transition="${t}"${available.has(t) ? '' : ' disabled'}>${l}</button>`).join('')
          : role === 'flagstate' ? '' : `
        ${available.has('EkBilgiYanitla') ? '<button type="button" class="btn dark" data-er-transition="EkBilgiYanitla">Respond to information request</button>' : ''}
        ${isMrv ? `<button type="button" class="btn" data-er-transition="IdareyeSun"${canWrite && available.has('IdareyeSun') ? '' : ' disabled'}>Submit to Administering Authority</button>` : ''}
        <button type="button" class="btn" data-er-transition="Gonder"${canWrite && available.has('Gonder') && !report.stale ? '' : ' disabled'}${report.stale ? ' title="Recalculate the report before submitting."' : ''}>Submit to Verifier</button>
        <button type="button" class="btn" data-er-transition="YenidenDuzenle"${canWrite && available.has('YenidenDuzenle') ? '' : ' disabled'}>Revise Report</button>
        <button type="button" class="btn" data-er-delete${canWrite && (report.canDelete ?? ['Taslak', 'DuzeltmeIstendi'].includes(report.status)) ? '' : ' disabled'}>Delete</button>`}
      </div>
    </div>
    <p data-er-error class="er-detail-empty" role="alert" hidden></p>
    <div class="er-detail-info er-detail-summary">
      ${erDetailPairs(shipPairs.slice(0, 2))}${erDetailPairs(shipPairs.slice(2))}${erDetailPairs(companyPairs)}
      ${erDetailPairs([[isFeu ? 'FEU RP status' : `${regime} ER status`, status()], ['Reporting period', report.period]])}
    </div>
    <nav id="er-detail-tabs" class="tabs mp-tabs" aria-label="Emission report sections">${tabs.map(([key, label]) =>
      `<button type="button" data-er-tab="${key}"${key === tab ? ' class="active" aria-current="page"' : ''}>${esc(label)}</button>`).join('')}</nav>
    <div class="er-detail-panel">${panel()}</div>`;
    if (report.canEditEquipment && (tab === 'equipment' || tab === 'sources')) bindReportMonitoringTable();
    if (tab === 'findings') erDrawFindings($('[data-er-findings]', detail), id, role === 'company' || role === 'verifier', isFeu, report.imo);
    if (tab === 'verification-revision') erDrawVr($('[data-er-vr]', detail), id, report);
    if (isFeu && tab === 'ghg') feuDrawIcb($('[data-feu-icb]', detail), id, feuRes(), report);
    const ix = $('[data-er-infox]', detail);
    if (ix) ix.onclick = ev => {
      ev.stopPropagation();
      const w = modal('Dismiss message', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
        <p>Once a message is dismissed you will no longer have access to it. Please confirm the dismissal of this message.</p></div>`,
        '<button type="button" class="btn" id="eiYes">Confirm</button><button type="button" class="btn" id="eiNo">Close</button>', { stacked: true, className: 'annual-fill-dialog' });
      $('#eiNo', w.el).onclick = w.close;
      $('#eiYes', w.el).onclick = () => { try { localStorage.setItem('vrNotice:' + infoKey, '1'); } catch (err) { /* yok */ } w.close(); draw(); };
    };
  }

  // Sunucuda MP yoksa (422) gemi sayfasındaki Monitoring Plan tablolarından doldur
  async function loadFromPlan() {
    try { return await api.loadReportDataFromPlan(id); }
    catch (error) {
      const s = SHIPS.find(x => String(x.imo) === String(report.imo));
      if (error.status !== 422 || !s) throw error;
      const mp = monitoringPlan(s);
      let eq = null, src = null;
      for (const e of mp.equipment || [])
        eq = await api.addReportEquipment(id, { name: e.name || '', appliedTo: e.appliedTo || '', technicalDescription: e.description || '' });
      for (const x of mp.sources || [])
        src = await api.addReportEmissionSource(id, { number: String(x.no ?? ''), identification: x.ident || '', sourceClass: x.cls || '',
          fuelTypes: x.fuels || '', monitoringMethod: x.method || '', equipmentDescription: x.equip || '', uncertainty: String(x.unc ?? ''),
          technicalDescription: x.other || '' });
      if (!eq && !src) throw error;
      return { items: eq?.items ?? report.equipment ?? [], sources: src?.items ?? report.sources ?? [] };
    }
  }

  function bindReportMonitoringTable() {
    const section = $('.er-equipment', detail);
    if (tab === 'equipment') {
      bindMonitoringTable(section, MEASURING_EQUIPMENT_TABLE, report.equipment || [], {
        add: equipment => api.addReportEquipment(id, equipment),
        edit: (rowId, equipment) => api.updateReportEquipment(id, rowId, equipment),
        remove: rowId => api.deleteReportEquipment(id, rowId),
        load: loadFromPlan,
        apply: result => {
          if (result.sources) report.sources = result.sources;
          report.equipment = result.items;
          return report.equipment;
        },
      });
    } else {
      bindMonitoringTable(section, EMISSION_SOURCES_TABLE, report.sources || [], {
        add: source => api.addReportEmissionSource(id, source),
        edit: (rowId, source) => api.updateReportEmissionSource(id, rowId, source),
        remove: rowId => api.deleteReportEmissionSource(id, rowId),
        load: loadFromPlan,
        apply: result => {
          if (result.sources) report.equipment = result.items;
          report.sources = result.sources || result.items;
          return report.sources;
        },
      });
    }
  }

  // FuelEU sekmelerinin düğmeleri
  function feuClick(button, event) {
    const d = button.dataset;
    const confirmBox = (title, text, onOk, okLabel = 'Confirm', cancelLabel = 'Cancel') => {
      const w = modal(title, `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span><div>${text}</div>
        <p class="er-create-error" id="feuCfErr" role="alert" hidden></p></div>`,
        `<button type="button" class="btn" id="feuCfOk">${okLabel}</button><button type="button" class="btn" id="feuCfNo">${cancelLabel}</button>`, { className: 'annual-fill-dialog' });
      $('#feuCfNo', w.el).onclick = w.close;
      $('#feuCfOk', w.el).onclick = async () => {
        const b = $('#feuCfOk', w.el); b.disabled = true;
        try { await onOk(); w.close(); }
        catch (e) { b.disabled = false; const er = $('#feuCfErr', w.el); er.textContent = (e && e.message) || 'The operation could not be completed.'; er.hidden = false; }
      };
    };
    if (d.feuSub) { feuResSub = d.feuSub; draw(); return true; }
    if (d.feuEdit === 'ship') { openMpShipDialog(feuSnap(), next => feuSave({ ship: next.ship, owner: next.owner })); return true; }
    if (d.feuEdit === 'company') { openFeuCompanyDialog(feuSnap(), next => feuSave(next)); return true; }
    if (d.feuUpdate) {
      const isShip = d.feuUpdate === 'ship';
      confirmBox(isShip ? 'Confirm ship data update' : 'Confirm company data update',
        `<p>${isShip ? 'Ship' : 'Company'} information will be overwritten. Please confirm</p>`, async () => {
          const b = feuFromShip(ship, report);
          await feuSave(isShip ? { ship: b.ship, owner: b.owner } : { company: b.company, contact: b.contact });
        });
      return true;
    }
    if (d.feuCons) {
      event.stopPropagation();
      popup(button, '<div class="item" data-go="view">View</div>', () => { const r = (report.sources || []).find(x => x.id === d.feuCons); if (r) openFeuConsumerView(r, feuParams); });
      return true;
    }
    if ('feuLoad' in d) {
      confirmBox('Load data from FuelEU MP', `<p>Please note that loading table from FuelEU Monitoring Plan will override any data already entered in Fuel Consumers.</p>
        <p>Please confirm loading data previously recorded in the FuelEU MP.</p>`, async () => {
          const r = await api.loadReportDataFromPlan(id);
          report.sources = r.sources || [];
          if (r.items) report.equipment = r.items;
          if (detail.isConnected) draw();
        });
      return true;
    }
    if ('feuDerog' in d) {
      const g = feuContent().derog || {}, ice = String(feuSnap().ship?.ice || ''), iceShip = Boolean(ice) && ice !== 'No Ice Class';
      const dlg = feuFormDialog('Edit ice/wind derogations', [
        { type: 'checkbox', key: 'iceClass', label: 'Benefit from the Ice Class (FuelEU Annex V)', value: iceShip, disabled: true },
        { type: 'checkbox', key: 'sailingIce', label: 'Benefit from sailing in ice (FuelEU Annex V)', value: g.sailingIce },
        { type: 'checkbox', key: 'wind', label: 'Benefit from wind factor (FuelEU Annex I)', value: g.wind },
      ], v => feuSave({ derog: { ...v, iceClass: iceShip } }));
      $('[data-f="sailingIce"]', dlg.el).addEventListener('change', e => {
        if (!e.target.checked) return;
        const m = modal('Warning', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
          <p>To exclude the additional energy used due to sailing in ice conditions from the calculation of the compliance balance the following information shall be reported:
          the date, time and position when entering and leaving the ice conditions, the amount of each type of fuel consumed and the distance travelled when sailing in ice
          conditions as well as the total distance travelled for all voyages during the reporting period.</p></div>`,
          '<button type="button" class="btn" id="feuIceOk">OK</button>', { stacked: true, className: 'annual-fill-dialog feu-warn' });
        $('#feuIceOk', m.el).onclick = m.close;
      });
      return true;
    }
    if ('feuWind' in d) {
      const w = feuContent().wind || {};
      feuFormDialog('Edit Benefit from wind factor', [
        { key: 'pwind', label: 'P<sub>wind</sub> [KW]', value: w.pwind }, { key: 'pprop', label: 'P<sub>prop</sub> [KW]', value: w.pprop },
      ], v => feuSave({ wind: v }));
      return true;
    }
    if ('feuTotals' in d) { openFeuTotalsEdit(feuRes(), feuSave); return true; }
    if ('feuAdddoc' in d) { openFeuAddDocument(report.period, doc => feuSave({ docs: [...(feuContent().docs || []), doc] })); return true; }
    if ('feuVol' in d) {
      feuFormDialog('Voluntary Reporting', [{ type: 'textarea', key: 'info', label: 'Additional information to facilitate the understanding of FuelEU Report', value: feuContent().voluntary?.info }],
        v => feuSave({ voluntary: v }));
      return true;
    }
    return false;
  }

  let busy = false;
  async function perform(button, task, fallback) {
    if (busy) return;
    busy = true;
    const error = $('[data-er-error]', detail);
    error.hidden = true;
    button.disabled = true;
    try {
      await task();
    } catch (failure) {
      error.textContent = failure.message || fallback;
      error.hidden = false;
    } finally {
      button.disabled = false;
      busy = false;
    }
  }

  detail.addEventListener('click', event => {
    const a = event.target.closest('[data-feu-doc]');
    if (!a) return;
    event.preventDefault();
    const d = (feuContent().docs || []).slice().sort((x, y) => String(x.at).localeCompare(String(y.at)))[+a.dataset.feuDoc];
    if (d?.data) { const l = document.createElement('a'); l.href = d.data; l.download = d.file; l.click(); }
  });
  detail.onclick = event => {
    const button = event.target.closest('button');
    if (!button || button.disabled) return;
    if (isFeu && feuClick(button, event)) return;
    if (button.hasAttribute('data-er-recalc')) {
      button.disabled = true;
      api.recalculateReport(id).then(next => { report = next; if (detail.isConnected) { draw(); erFlashStatus(detail); } toast('The report total has been recalculated from the current data.'); })
        .catch(e => { button.disabled = false; toast((e && e.message) || 'The report could not be recalculated.'); });
      return;
    }
    if (button.hasAttribute('data-er-genver')) {
      const n = (report.events || []).filter(e => !e.rejected && (e.note || '').startsWith(ER_DOCV)).length;
      openGenerateVersion(isFeu ? 'Generate FEU RP document version' : 'Generate ER document version', report, n, async obs => {
        report = await api.generateReportVersion(id, obs);
        if (detail.isConnected) { draw(); erFlashStatus(detail); }
      });
      return;
    }
    const { erNav, erMenu, erTab, erTransition } = button.dataset;
    if (erNav) {
      location.hash = erNav === 'ship' ? shipPath : state.role === 'company' ? '#private/myfleet' : ROLES[state.role].home;
    } else if (erTab) {
      location.hash = erDetailPath(id, erTab);
    } else if (button.dataset.erSub) {
      erResultsSub = button.dataset.erSub;
      if (detail.isConnected) draw();
    } else if (button.dataset.erTot) {
      erTotalsRegime = button.dataset.erTot;
      if (detail.isConnected) draw();
    } else if (button.hasAttribute('data-er-vol-edit')) {
      const v = report.content?.voluntary || erVolGet(id);
      const m = modal('Voluntary Reporting', `
        <div style="display:flex;flex-direction:column;gap:10px;min-width:520px">
          <label class="l">Additional information to facilitate the understanding of the reported average operational energy efficiency indicators
            <textarea id="erVolInfo" rows="4" style="width:100%;margin-top:4px">${esc(v.info || '')}</textarea></label>
          <label class="l">Average density of the cargo transported
            <input id="erVolDen" style="width:100%;margin-top:4px" value="${esc(v.density || '')}"></label>
        </div>`, '<button type="button" class="btn dark" id="erVolSave">Save</button><button type="button" class="btn" id="erVolClose">Close</button>');
      $('#erVolClose').onclick = m.close;
      $('#erVolSave').onclick = () => {
        const voluntary = { info: $('#erVolInfo').value.trim(), density: $('#erVolDen').value.trim() };
        api.saveReportContent(id, { ...(report.content || {}), voluntary }).then(r => {
          report.content = r.content; erVolSet(id, {});
          m.close();
          if (detail.isConnected) draw();
        }).catch(e => toast((e && e.message) || 'Could not save.'));
      };
    } else if (erMenu) {
      event.stopPropagation();
      // H29: menüler geminin kendi planını / raporlarını açar (Türkçe iç sayfalar #private/mplans, #private/ereports değil)
      const sh = SHIPS.find(x => x._imo === report.imo || x.imo === report.imo);
      if (erMenu === 'mp') {
        const plan = (sh?._mpPlans || {})[isFeu ? 'FuelEu' : 'Mrv'];
        popup(button, plan ? `<div class="item" data-go="open">${isFeu ? 'FEU' : 'MRV'} Monitoring Plan</div>`
          : '<div class="item disabled" aria-disabled="true">No monitoring plan</div>', () => { location.hash = mpPath(report.imo, plan); });
      } else if (erMenu === 'reports') {
        const list = [...(sh?._ers || []), ...(sh?._feus || [])];
        const items = (list.length ? list : [report]).map(r => `<div class="item" data-go="${esc(r.id)}">${esc(r.regime === 'FuelEu' ? 'FEU' : 'MRV')} ${esc(r.period)}${r.id === report.id ? ' (current)' : ''}</div>`).join('');
        popup(button, items, go => { if (go !== report.id) location.hash = erDetailPath(go); });
      } else popup(button, '<div class="item" data-go="open">Print to PDF</div>', async () => erPrintSnapshot(await erCurrentDocument(id), `current (revision ${report.revision})`));
    } else if (button.hasAttribute('data-er-history')) {
      const history = modal('Data history', erDetailHistory(report.events), '<button type="button" class="btn" data-er-close>Close</button>');
      $('[data-er-close]', history.el).onclick = history.close;
    } else if (button.dataset.erVer) {
      event.stopPropagation();
      // B1: sürümün saklanan içeriği (doğrulama / gönderim anındaki rapor) yazdırılabilir belge olarak açılır
      const evId = button.dataset.erEvt, hasSnap = button.dataset.erSnap === '1', ver = button.dataset.erVer;
      popup(button, '<div class="item" data-go="download">Download</div><div class="item disabled">Edit</div><div class="item disabled">Delete</div>',
        async go => {
          if (go !== 'download') return;
          if (!hasSnap || !evId) {
            toast('The content of this version was not stored (created before versioning). The current report is exported instead.');
            erPrintSnapshot(await erCurrentDocument(id), `current (revision ${report.revision})`); return;
          }
          try { erPrintSnapshot(await api.reportVersionSnapshot(id, evId), ver); }
          catch (e) { toast((e && e.message) || 'The document version could not be loaded.'); }
        });
    } else if (erTransition === 'Gonder' || erTransition === 'IdareyeSun') {
      // THETIS: onay → yükleniyor → durum "Submitted to Verifier" / "Submitted to Administering Authority" (isteğe bağlı belge sürümü)
      const toCommission = erTransition === 'IdareyeSun';
      const target = toCommission ? 'Submitted to Administering Authority' : 'Submitted to Verifier';
      const m = modal(toCommission ? 'Submit to Administering Authority' : 'Submit to Verifier', `<div class="er-confirm">
          <p>${isFeu ? 'FuelEU Report' : 'Emission Report'} status will be changed to <b>${target}</b>.</p>
          <p>${toCommission ? 'This finalizes the emission report workflow. The report can no longer be amended by the company.'
            : 'Company will not be able to amend the report while report is submitted to verifier.'}</p>
          ${isFeu && !toCommission ? '<p>Please confirm the status change. A FuelEU Report document version will be generated.</p>' : `
          <p>Please indicate if a new document version should be generated and confirm the status change.</p>
          <label class="l"><input type="checkbox" id="erGenVer"> Generate ER document version</label>`}</div>`,
        '<button type="button" class="btn dark" id="erSubOk">Confirm</button><button type="button" class="btn" id="erSubCancel">Cancel</button>');
      $('#erSubCancel').onclick = m.close;
      $('#erSubOk').onclick = () => {
        const genVer = isFeu && !toCommission ? true : $('#erGenVer').checked;
        m.close();
        const user = (CURRENT_ME && (CURRENT_ME.fullName || CURRENT_ME.userName)) || '';
        perform(button, async () => {
          const overlay = erLoading();
          try {
            [report] = await Promise.all([
              api.reportTransition(id, erTransition, genVer ? `${ER_DOCV}|${user}` : undefined),
              new Promise(resolve => setTimeout(resolve, 700)),
            ]);
          } finally { overlay.remove(); }
          if (CURRENT_ME) loadRealShips(CURRENT_ME);
          if (!detail.isConnected) return;
          if (genVer && !isFeu && tab !== 'report-revision') { erFlashNext = true; location.hash = erDetailPath(id, 'report-revision'); return; }
          draw(); erFlashStatus(detail);
        }, 'The report status could not be updated.');
      };
    } else if (['DogrulamayaBasla', 'Dogrula', 'OlumsuzSonucla', 'DuzeltmeIste'].includes(erTransition)) {
      const V = {
        DogrulamayaBasla: ['Start Verification', 'Verification in progress', 'Company will not be able to amend the report while it is under verification.'],
        Dogrula: ['Verified as Satisfactory', 'Verified as Satisfactory', 'Verifier acknowledges that Emission report has been verified as satisfactory against the Regulation and Monitoring Plan.'],
        OlumsuzSonucla: ['Not Compliant', 'Not Compliant', 'Verifier acknowledges that Emission report does not comply with the Regulation and Monitoring Plan.'],
        DuzeltmeIste: ['Submit to Company', 'Under Revision', 'Company will be able to amend the report and submit it again to the verifier.'],
      }[erTransition];
      const RN = isFeu ? 'FuelEU Report' : 'Emission Report';
      const reasonRequired = ['DuzeltmeIste', 'OlumsuzSonucla'].includes(erTransition);
      const why = isFeu ? V[2].replace('Emission report', 'FuelEU Report').replace('Monitoring Plan', 'FuelEU Monitoring Plan') : V[2];
      const m = modal(V[0], `<div class="er-confirm">
          <p>${RN} status will be changed to <b>${V[1]}</b>.</p><p>${why}</p>
          ${isFeu ? '<p>Please confirm the status change. A FuelEU Report document version will be generated.</p>' : `
          <p>Please indicate if a new document version should be generated and confirm the status change.</p>
          <label class="l"><input type="checkbox" id="erGenVer" checked> Generate ER document version</label>`}
          ${erTransition === 'DogrulamayaBasla' ? '' : `<label class="l" for="erVNote"><b>${reasonRequired ? 'Reason (sent to the company) *' : 'Comments for the company'}</b></label>
          <textarea id="erVNote" rows="4" maxlength="1500" style="width:100%;box-sizing:border-box"></textarea>
          <p class="er-create-error" id="erVErr" role="alert" hidden></p>`}</div>`,
        '<button type="button" class="btn dark" id="erVOk">Confirm</button><button type="button" class="btn" id="erVCancel">Cancel</button>');
      $('#erVCancel').onclick = m.close;
      $('#erVOk').onclick = () => {
        // H33: iade / olumsuz sonuçta gerekçe zorunlu; şirkete e-postayla iletilir ve rapor geçmişinde görünür
        const comment = ($('#erVNote', m.el)?.value || '').replace(/\|/g, '/').trim();
        if (reasonRequired && !comment) { const e = $('#erVErr', m.el); e.textContent = 'Please enter the reason.'; e.hidden = false; return; }
        const genVer = isFeu ? true : $('#erGenVer').checked;
        m.close();
        const user = (CURRENT_ME && (CURRENT_ME.fullName || CURRENT_ME.userName)) || '';
        perform(button, async () => {
          report = await api.reportTransition(id, erTransition, genVer ? `${ER_DOCV}|${user}|${comment}` : (comment || undefined));
          if (CURRENT_ME) loadRealShips(CURRENT_ME);
          if (!detail.isConnected) return;
          if (genVer && tab !== 'report-revision') { erFlashNext = true; location.hash = erDetailPath(id, 'report-revision'); return; }
          draw(); erFlashStatus(detail);
        }, 'The report status could not be updated.');
      };
    } else if (erTransition === 'YenidenDuzenle') {
      // THETIS C18 "Company Revises ER" → Under Revision
      const m = modal('Revise Report', `<div class="er-confirm">
          <p>${isFeu ? 'FuelEU Report' : 'Emission Report'} status will be changed to <b>Under Revision</b>.</p>
          <p>The company will be able to amend the report and submit it again to the verifier.</p></div>`,
        '<button type="button" class="btn dark" id="erRevOk">Confirm</button><button type="button" class="btn" id="erRevCancel">Cancel</button>');
      $('#erRevCancel').onclick = m.close;
      $('#erRevOk').onclick = () => {
        m.close();
        perform(button, async () => {
          report = await api.reportTransition(id, erTransition);
          if (CURRENT_ME) loadRealShips(CURRENT_ME);
          if (detail.isConnected) { draw(); erFlashStatus(detail); }
        }, 'The report status could not be updated.');
      };
    } else if (ER_NOTE_ACTIONS[erTransition]) {
      // H38 / H39: idari işlem ve şirket yanıtı içerikli ve onaylı; karşı tarafa e-posta gider
      const [title, label, info] = ER_NOTE_ACTIONS[erTransition];
      const m = modal(title, `<div class="er-confirm"><p>${info}</p>
          <label class="l" for="erActNote"><b>${label} *</b></label>
          <textarea id="erActNote" rows="5" maxlength="2000" style="width:100%;box-sizing:border-box"></textarea>
          <p class="er-create-error" id="erActErr" role="alert" hidden></p></div>`,
        '<button type="button" class="btn dark" id="erActOk">Confirm</button><button type="button" class="btn" id="erActCancel">Cancel</button>');
      $('#erActCancel', m.el).onclick = m.close;
      $('#erActNote', m.el).focus();
      $('#erActOk', m.el).onclick = () => {
        const note = $('#erActNote', m.el).value.trim();
        if (!note) { const e = $('#erActErr', m.el); e.textContent = `Please fill in: ${label}.`; e.hidden = false; return; }
        m.close();
        perform(button, async () => {
          report = await api.reportTransition(id, erTransition, note);
          if (detail.isConnected) { draw(); erFlashStatus(detail); }
          toast(erTransition === 'EkBilgiYanitla' ? 'Your response has been sent to the Administering Authority.' : 'The company has been notified by email.');
        }, 'The report status could not be updated.');
      };
    } else if (erTransition) {
      perform(button, async () => {
        report = await api.reportTransition(id, erTransition);
        if (detail.isConnected) draw();
      }, 'The report status could not be updated.');
    } else if (button.hasAttribute('data-er-delete')) {
      openErDelete(report, async () => { toast('Emission report deleted'); if (CURRENT_ME) await loadRealShips(CURRENT_ME); location.hash = '#private/myfleet'; });
    }
  };
  draw();
  if (erFlashNext) { erFlashNext = false; erFlashStatus(detail); }
}

// ---- ER "Misstatements or Non-conformities" (THETIS): Number · Reported on ↓ · Regulation reference · Status · Description · Reported by ----
const FINDING_LABEL = { Misstatement: 'Misstatement', NonConformity: 'Non-conformity' };
const erStamp = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
async function erDrawFindings(box, reportId, canEdit, feu = false, imo = '') {
  if (!box) return;
  let list;
  try { list = (await api.reportFindings(reportId)).findings || []; }
  catch (e) { box.innerHTML = `<p role="alert">${esc((e && e.message) || 'The records could not be loaded.')}</p>`; return; }
  if (!box.isConnected) return;
  // FuelEU "Verification Findings": Reported on ↓ · Finding · Regulation reference · Status · Description · Reported by
  box.innerHTML = `<table class="grid cfg-grid er-fgrid"><thead><tr><th></th>${feu ? '<th>Reported on ↓</th><th>Finding</th>' : '<th>Number</th><th>Reported on ↓</th>'}<th>Regulation reference</th><th>Status</th><th>Related voyage</th><th>Description</th><th>Requested from the company</th><th>Reported by</th></tr></thead>
    <tbody>${list.length ? list.map((f, i) => `<tr><td><button type="button" class="btn split" data-erf="${i}">Actions<i></i></button></td>
      ${feu ? `<td>${esc(erStamp(f.reportedAt))}</td><td>${esc(FINDING_LABEL[f.finding] || f.finding)}</td>` : `<td>${f.number}</td><td>${esc(erStamp(f.reportedAt))}</td>`}<td>${esc(f.regulationReference || '')}</td><td>${esc(f.status)}</td>
      <td class="erf-voyage">${f.voyage ? `<b>${esc(f.voyage)}</b>` : ''}</td>
      <td class="cfg-ellipsis" title="${esc(f.description)}">${esc(f.description)}</td>
      <td class="cfg-ellipsis" title="${esc(f.requestedAction || '')}">${esc(f.requestedAction || '')}${f.dueDate ? `<small class="erf-due">${esc(i18n('Due date'))}: ${esc(mapsDate(f.dueDate))}</small>` : ''}</td>
      <td>${esc(f.reportedBy)}${f.reportedByOrg ? `<small class="erf-org">${esc(f.reportedByOrg)}</small>` : ''}</td></tr>`).join('')
      : '<tr><td colspan="9">No records found!</td></tr>'}</tbody></table>
    <div class="pager">${pagerHtml(list.length ? 1 : 0, list.length ? 1 : 0, !list.length)}<span class="cfg-count">${list.length
      ? `Displaying 1 - ${list.length} of ${list.length}` : 'No data to display'}</span></div>
    <div class="formbtns"><button type="button" class="btn" id="erfAdd"${canEdit ? '' : ' disabled'}>${feu ? 'Add Finding' : 'Add Non-conformity'}</button></div>`;
  const reload = () => erDrawFindings(box, reportId, canEdit, feu, imo);
  $('#erfAdd', box).onclick = () => { if (canEdit) openErFinding(reportId, null, reload, false, feu, imo); };
  box.onclick = e => {
    const b = e.target.closest('[data-erf]'); if (!b) return; e.stopPropagation();
    const f = list[Number(b.dataset.erf)];
    popup(b, `<div class="item" data-go="view">${canEdit ? 'Edit' : 'View'}</div>`, () => openErFinding(reportId, f, reload, !canEdit, feu, imo));
  };
}
function openErFinding(reportId, f, onSaved, readOnly = false, feu = false, imo = '') {
  const x = f || {};
  const sel = (id, opts, cur) => `<select id="${id}"${readOnly ? ' disabled' : ''}><option value=""></option>${opts.map(([v, l]) => `<option value="${v}"${v === cur ? ' selected' : ''}>${l}</option>`).join('')}</select>`;
  const m = modal(feu ? (f ? 'Edit Verification Finding' : 'Add Verification Finding') : (f ? 'Edit non-conformity' : 'Add non-conformity'), `<div class="cfg-head erf-head">
      ${field('Reported on', erStamp(x.reportedAt))}${field('Reported by', x.reportedBy || '')}
      ${field('Last edited on', erStamp(x.editedAt))}${field('Last edited by', x.editedBy || '')}
      ${feu ? '' : `${field('Number', x.number || '')}${field('', '')}`}</div>
    <form class="cfg-form erf-form" data-nosubmit>
      <div class="cfg-row"><label for="erfType">Finding *</label><div>${sel('erfType', [['Misstatement', 'Misstatement'], ['NonConformity', 'Non-conformity']], x.finding)}</div></div>
      <div class="cfg-row"><label for="erfRef">Regulation reference</label><div><input id="erfRef" maxlength="200" value="${esc(x.regulationReference || '')}"${readOnly ? ' disabled' : ''}></div></div>
      <div class="cfg-row"><label for="erfStatus">Status *</label><div>${sel('erfStatus', [['Open', 'Open'], ['Closed', 'Closed']], x.status)}</div></div>
      <div class="cfg-row"><label for="erfDesc">Description *</label><div><textarea id="erfDesc" rows="3" maxlength="4000"${readOnly ? ' disabled' : ''}>${esc(x.description || '')}</textarea></div></div>
      <div class="cfg-row"><label for="erfVoyage">Related voyage</label><div><select id="erfVoyage"${readOnly ? ' disabled' : ''}><option value="${esc(x.voyageId || '')}">${esc(x.voyage || '')}</option></select>
        <small class="erf-hint">${esc(i18n('Optional. The finding stays on the report; the company also sees it next to this voyage or port stay on the map.'))}</small></div></div>
      <div class="cfg-row"><label for="erfReq">Requested from the company</label><div><textarea id="erfReq" rows="2" maxlength="2000"${readOnly ? ' disabled' : ''}>${esc(x.requestedAction || '')}</textarea></div></div>
      <div class="cfg-row"><label for="erfDue">Due date</label><div><input type="date" id="erfDue" value="${esc(x.dueDate || '')}"${readOnly ? ' disabled' : ''}></div></div>
      <p class="er-create-error" id="erfErr" role="alert" hidden></p></form>`,
    `${readOnly ? '' : '<button type="button" class="btn" id="erfSave">Save</button>'}<button type="button" class="btn" id="erfCancel">Cancel</button>`,
    { stacked: true, className: 'cfg-dialog erf-dialog' });
  const el = m.el;
  $('#erfCancel', el).onclick = m.close;
  // ilgili kayıt seçenekleri: raporun dönemindeki seferler ve liman kalışları (sefer no · limanlar · tarih)
  if (imo && !readOnly) api.shipVoyages(imo).then(r => {
    const box = $('#erfVoyage', el); if (!box) return;
    const label = v => [v.voyageNo, v.departurePort === v.arrivalPort ? `${v.arrivalPort} (${i18n('port stay')})` : `${v.departurePort} → ${v.arrivalPort}`,
      `${fmtDMY(v.departureDate < v.arrivalDate ? v.departureDate : v.arrivalDate)}`].filter(Boolean).join(' · ');
    const list = (r.voyages || []).slice().sort((a, b) => String(a.arrivalDate).localeCompare(String(b.arrivalDate)));
    box.innerHTML = '<option value=""></option>' + list.map(v => `<option value="${esc(v.id)}"${v.id === x.voyageId ? ' selected' : ''}>${esc(label(v))}</option>`).join('');
  }).catch(() => {});
  if (readOnly) return;
  $('#erfSave', el).onclick = async () => {
    const err = $('#erfErr', el), val = id => $(id, el).value.trim();
    const miss = [['#erfType', 'Finding'], ['#erfStatus', 'Status'], ['#erfDesc', 'Description']].filter(([id]) => !val(id)).map(([, l]) => l);
    if (miss.length) { err.textContent = 'Please fill in the mandatory fields: ' + miss.join(', '); err.hidden = false; return; }
    try {
      await api.saveReportFinding(reportId, { finding: val('#erfType'), regulationReference: val('#erfRef'), status: val('#erfStatus'), description: val('#erfDesc'),
        voyageId: val('#erfVoyage') || null, requestedAction: val('#erfReq') || null, dueDate: val('#erfDue') || null }, f?.id);
      m.close(); toast(feu ? (f ? 'Finding saved' : 'Finding added') : (f ? 'Non-conformity saved' : 'Non-conformity added')); onSaved();
    } catch (e) { err.textContent = (e && e.message) || 'The record could not be saved.'; err.hidden = false; }
  };
  $('#erfType', el).focus();
}

// ---- THETIS "Verification Report revision" (V10): VR belge sürümleri + DoC ----
const VR_STATUS_LABEL = { PendingErAssessment: 'Pending ER Assessment', Unsatisfactory: 'Unsatisfactory', Satisfactory: 'Satisfactory' };
const VR_DESC = [['allIssues', 'All issues relevant to the work carried out by the verifier'],
  ['procedures', 'Summary of procedures including site visits or waiving reasons'], ['changes', 'Summary of changes to the MP and activity data'],
  ['verificationStatement', 'Verification statement'], ['uncorrected', 'Description of uncorrected misstatements and non-conformities'],
  ['recommendations', 'Recommendations for improvement']];
const vrD = d => d ? `${d.slice(8, 10)}-${d.slice(5, 7)}-${d.slice(0, 4)}` : '';
const vrStamp = v => v ? `${fmtDMY(v)} ${new Date(v).toTimeString().slice(0, 5)}` : '';
const vrDaysTo = d => Math.round((new Date(d + 'T00:00:00') - new Date(new Date().toDateString())) / 864e5);
async function erDrawVr(box, reportId, report) {
  if (!box) return;
  let info;
  try { info = await api.verificationReports(reportId); }
  catch (e) { box.innerHTML = `<p role="alert">${esc((e && e.message) || 'The verification reports could not be loaded.')}</p>`; return; }
  if (!box.isConnected) return;
  const list = info.versions || [], feuVr = info.regime === 'FuelEu';
  box.innerHTML = `<div class="er-res"><table class="grid compact er-vrgrid">
      <thead><tr><th class="nosort" rowspan="2"></th><th class="nosort" rowspan="2">Date <span class="arrow">↓</span></th><th class="nosort" rowspan="2">Version</th>
        <th class="nosort" rowspan="2">Status</th>${feuVr ? '<th class="nosort" rowspan="2">Recommendations for improvement</th>' : ''}<th class="nosort" rowspan="2">Misstatements</th><th class="nosort" rowspan="2">Non-conformities</th>
        <th class="nosort er-grp" colspan="3">Generated by</th><th class="nosort" rowspan="2">Observations</th></tr>
        <tr><th class="nosort">User</th><th class="nosort">Entity</th><th class="nosort">Entity name</th></tr></thead>
      <tbody>${list.length ? list.map((v, i) => `<tr><td class="act"><button type="button" class="actbtn split" data-vr="${i}">Actions<i></i></button></td>
        <td>${esc(vrStamp(v.createdAt))}</td><td>${v.version}</td><td>${esc(VR_STATUS_LABEL[v.status])}</td>
        ${feuVr ? `<td class="cfg-ellipsis" title="${esc(v.recommendations || '')}">${v.recommendations ? 1 : 0}</td>` : ''}<td>${v.misstatements}</td><td>${v.nonConformities}</td>
        <td>${esc(v.createdBy)}</td><td>Verifier</td><td class="cfg-ellipsis" title="${esc(v.entityName)}">${esc(v.entityName)}</td>
        <td class="cfg-ellipsis" title="${esc(v.observations || '')}">${esc(v.observations || '')}</td></tr>`).join('')
        : `<tr><td colspan="${feuVr ? 11 : 10}" class="none">No records found!</td></tr>`}</tbody></table>
      <div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a>
        <span class="right">${list.length ? `Displaying 1 - ${list.length} of ${list.length}` : 'No data to display'}</span></div></div>
    <div class="er-res"><button type="button" class="btn dark" id="vrGen"${info.canEdit ? '' : ' disabled'}>Generate VR document version</button></div>`;
  const reload = () => erDrawVr(box, reportId, report);
  $('#vrGen', box).onclick = () => { if (info.canEdit) (feuVr ? openFeuVrDialog : openVrDialog)(reportId, info, null, reload); };
  box.onclick = e => {
    const b = e.target.closest('[data-vr]'); if (!b) return; e.stopPropagation();
    const v = list[Number(b.dataset.vr)], hasDoc = Boolean(v.docStatus);
    popup(b, `<div class="item${info.canEdit ? '' : ' disabled'}" data-go="edit">Edit</div><div class="item${info.canEdit ? '' : ' disabled'}" data-go="delete">Delete</div>
      <div class="item">Download <span>›</span><div class="menu sub"><div class="item" data-go="dl-vr">VR</div>
        ${feuVr ? '' : hasDoc ? '<div class="item" data-go="dl-doc">DoC</div>' : '<div class="item disabled" aria-disabled="true">DoC</div>'}</div></div>`, go => {
      if (go === 'edit' && info.canEdit) (feuVr ? openFeuVrDialog : openVrDialog)(reportId, info, v, reload);
      else if (go === 'delete' && info.canEdit) {
        const w = modal('Delete', `<div class="annual-fill-message"><span class="annual-fill-icon warn" aria-hidden="true">!</span>
          <p>Verification Report version ${v.version} will be deleted. Do you want to continue?</p></div>`,
          '<button type="button" class="btn" id="vrDelYes">Confirm</button><button type="button" class="btn" id="vrDelNo">Close</button>', { stacked: true, className: 'annual-fill-dialog' });
        $('#vrDelNo', w.el).onclick = w.close;
        $('#vrDelYes', w.el).onclick = async () => { try { await api.deleteVerificationReport(reportId, v.id); w.close(); toast('Verification report version deleted'); reload(); } catch (err) { toast(err.message || 'Could not delete.'); } };
      } else if (go === 'dl-vr') vrPrint(info, v, 'vr');
      else if (go === 'dl-doc' && hasDoc) vrPrint(info, v, 'doc');
    });
  };
}
function openVrDialog(reportId, info, v, onSaved) {
  const x = v || {};
  const status = v ? v.status : info.vrStatus, satisfactory = status === 'Satisfactory';
  const me = CURRENT_ME?.fullName || CURRENT_ME?.userName || '';
  const now = new Date().toISOString();
  const desc = Object.fromEntries(VR_DESC.map(([k]) => [k, x[k] || '']));
  const expiry = v?.docExpiryDate || info.docExpiryDate;
  const opt = (list, cur) => ['', ...list].map(o => `<option${o === (cur || '') ? ' selected' : ''}>${esc(o)}</option>`).join('');
  const sigs = [...new Set([...(info.signatories || []), ...(x.vrSignatory ? [x.vrSignatory] : []), ...(x.docSignatory ? [x.docSignatory] : [])])];
  const row = (label, input, req = false) => `<div class="cfg-row"><label>${label}${req ? ' *' : ''}</label><div>${input}</div></div>`;
  const m = modal(v ? 'Edit VR document version' : 'Generate VR document version', `
    <div class="cfg-head vr-head">${field('Date', vrStamp(x.createdAt || now))}${field('Generated by', x.createdBy || me)}
      ${field('Last edited on', vrStamp(x.editedAt || now))}${field('Last edited by', x.editedBy || me)}
      ${field('ER Status', erDetailStatus(x.erStatus || info.erStatus))}${field('Reporting Period', info.period)}
      ${field('VR Status', VR_STATUS_LABEL[status])}${field('VR Version', x.version || ((info.versions || []).reduce((n, y) => Math.max(n, y.version), 0) + 1))}</div>
    <div class="tabs cfg-mtabs"><button type="button" class="active" data-vr-tab="part">Verification Report Particulars</button><button type="button" data-vr-tab="desc">Descriptive Elements</button></div>
    <form class="cfg-form vr-form" data-vr-pane="part" data-nosubmit autocomplete="off">
      ${row('MP Reference', `<select id="vrMp"${x.mpNotInThetis ? ' disabled' : ''}>${opt(info.mpReferences || [], x.mpReference)}</select>`, true)}
      <div class="cfg-row"><span></span><div><label class="vr-chk"><input type="checkbox" id="vrMpOut"${x.mpNotInThetis ? ' checked' : ''}> MP not in MRV-TR</label>
        <button type="button" class="acc-tip" data-tip="Select when the monitoring plan assessed by the verifier is not recorded in MRV-TR.">?</button></div></div>
      ${row('Emission Report', esc(x.erReference || info.erReference || ''))}${row('Reporting Period', esc(info.period))}
      ${row('ER Status', esc(erDetailStatus(x.erStatus || info.erStatus)))}
      ${row('VR Date', `<input type="date" id="vrDate" value="${esc(x.vrDate || '')}">`, true)}
      ${row('VR Signatory', `<select id="vrSig">${opt(sigs, x.vrSignatory)}</select>`)}
      ${row('Standards used', `<input id="vrStd" maxlength="500" value="${esc(x.standardsUsed || '')}">`)}
      <div class="cfg-row"><label>DoC issue date${satisfactory ? ' *' : ''}</label><div class="vr-doc"><button type="button" class="acc-tip" data-tip="The DoC is issued only when the VR status is Satisfactory (emission report verified as satisfactory).">?</button>
        <input type="date" id="vrDoc" value="${esc(x.docIssueDate || '')}"${satisfactory ? '' : ' disabled'}></div></div>
      ${row('DoC expiry date', satisfactory ? `${esc(vrD(expiry))} (${vrDaysTo(expiry) >= 0 ? `${vrDaysTo(expiry)} days to expire` : 'expired'})` : '')}
      ${row('DoC Signatory', `<select id="vrDocSig"${satisfactory ? '' : ' disabled'}>${opt(sigs, x.docSignatory)}</select>`)}
      ${row('Observations', `<textarea id="vrObs" rows="3" maxlength="8000">${esc(x.observations || '')}</textarea>`)}
      <p class="er-create-error" id="vrErr" role="alert" hidden></p>
    </form>
    <div class="vr-desc" data-vr-pane="desc" hidden>${VR_DESC.map(([k, l]) => `<div class="vr-desc-item"><div class="vr-desc-title">${l}</div>
      <div class="vr-desc-text" data-vr-text="${k}">${esc(desc[k])}</div><button type="button" class="btn" data-vr-edit="${k}">Edit</button></div>`).join('')}</div>`,
    '<button type="button" class="btn" id="vrSave">Save</button><button type="button" class="btn" id="vrClose">Close</button>',
    { stacked: true, className: 'cfg-dialog vr-dialog' });
  const el = m.el;
  el.querySelectorAll('.acc-tip').forEach(b => b.onclick = e => { e.preventDefault(); toast(b.dataset.tip); });
  $('#vrClose', el).onclick = m.close;
  $('#vrMpOut', el).onchange = e => { $('#vrMp', el).disabled = e.target.checked; if (e.target.checked) $('#vrMp', el).value = ''; };
  el.querySelectorAll('[data-vr-tab]').forEach(b => b.onclick = () => {
    el.querySelectorAll('[data-vr-tab]').forEach(y => y.classList.toggle('active', y === b));
    el.querySelectorAll('[data-vr-pane]').forEach(p => { p.hidden = p.dataset.vrPane !== b.dataset.vrTab; });
  });
  el.querySelectorAll('[data-vr-edit]').forEach(b => b.onclick = () => {
    const k = b.dataset.vrEdit, title = VR_DESC.find(d => d[0] === k)[1];
    const w = modal(title, `<textarea id="vrTxt" class="cfg-obs-input" rows="10" maxlength="8000">${esc(desc[k])}</textarea>`,
      '<button type="button" class="btn" id="vrTxtOk">Save</button><button type="button" class="btn" id="vrTxtNo">Close</button>', { stacked: true, className: 'vr-text-dialog' });
    $('#vrTxtNo', w.el).onclick = w.close;
    $('#vrTxtOk', w.el).onclick = () => { desc[k] = $('#vrTxt', w.el).value; $(`[data-vr-text="${k}"]`, el).textContent = desc[k]; w.close(); };
    $('#vrTxt', w.el).focus();
  });
  $('#vrSave', el).onclick = async () => {
    const err = $('#vrErr', el), out = $('#vrMpOut', el).checked;
    const body = { mpReference: out ? null : $('#vrMp', el).value || null, mpNotInThetis: out, vrDate: $('#vrDate', el).value || null,
      vrSignatory: $('#vrSig', el).value || null, standardsUsed: $('#vrStd', el).value, docIssueDate: satisfactory ? $('#vrDoc', el).value || null : null,
      docSignatory: satisfactory ? $('#vrDocSig', el).value || null : null, observations: $('#vrObs', el).value, ...desc };
    const miss = [[!out && !body.mpReference, 'MP Reference'], [!body.vrDate, 'VR Date'], [satisfactory && !body.docIssueDate, 'DoC issue date']].filter(([b]) => b).map(([, l]) => l);
    const showErr = t => { $('[data-vr-tab="part"]', el).click(); err.textContent = t; err.hidden = false; };
    if (miss.length) return showErr('Please fill in the mandatory fields: ' + miss.join(', '));
    try { await api.saveVerificationReport(reportId, body, v?.id); m.close(); toast(v ? 'Verification report version saved' : 'Verification report version generated'); onSaved(); }
    catch (e) { showErr((e && e.message) || 'The verification report could not be saved.'); }
  };
}
// ---- FuelEU "Generate VR document version" (THETIS 10.2.2): Particulars + açıklama sekmeleri, "Update from previous VR version" ----
const FEU_VR_TABS = [['procedures', 'Summary of the procedures followed during the verification'],
  ['verificationStatement', 'Result of the verification of FuelEU Report'],
  ['uncorrected', 'Misstatements and non-conformities not corrected'], ['recommendations', 'Recommendations for improvement']];
function openFeuVrDialog(reportId, info, v, onSaved) {
  let x = v || {};
  const me = CURRENT_ME?.fullName || CURRENT_ME?.userName || '', now = new Date().toISOString();
  const status = v ? v.status : info.vrStatus;
  const opt = (list, cur) => ['', ...list].map(o => `<option${o === (cur || '') ? ' selected' : ''}>${esc(o)}</option>`).join('');
  const sigs = [...new Set([...(info.signatories || []), ...(x.vrSignatory ? [x.vrSignatory] : [])])];
  const row = (label, input, req = false) => `<div class="cfg-row"><label>${label}${req ? ' *' : ''}</label><div>${input}</div></div>`;
  const PH = 'name, title, first name, surname, job title';
  const m = modal(v ? 'Edit VR document version' : 'Generate VR document version', `
    <div class="cfg-head vr-head">${field('Date', vrStamp(x.createdAt || now))}${field('Generated by', x.createdBy || me)}
      ${field('Last edited on', vrStamp(x.editedAt || now))}${field('Last edited by', x.editedBy || me)}
      ${field('FEU RP Status', erDetailStatus(x.erStatus || info.erStatus))}${field('Reporting Period', info.period)}
      ${field('VR Status', VR_STATUS_LABEL[status])}${field('VR Version', x.version || ((info.versions || []).reduce((n, y) => Math.max(n, y.version), 0) + 1))}</div>
    <div class="tabs cfg-mtabs vr-tabs"><button type="button" class="active" data-vr-tab="part">Verification Report Particulars</button>
      ${FEU_VR_TABS.map(([k, l]) => `<button type="button" data-vr-tab="${k}">${l}</button>`).join('')}</div>
    <form class="cfg-form vr-form" data-vr-pane="part" data-nosubmit autocomplete="off">
      ${row('MP Reference', `<select id="fvMp"${x.mpNotInThetis ? ' disabled' : ''}>${opt(info.mpReferences || [], x.mpReference)}</select>`, true)}
      <div class="cfg-row"><span></span><div><label class="vr-chk"><input type="checkbox" id="fvMpOut"${x.mpNotInThetis || !(info.mpReferences || []).length ? ' checked' : ''}> MP not in MRV-TR</label>
        <button type="button" class="acc-tip" data-tip="Select when the FuelEU monitoring plan assessed by the verifier is not recorded in MRV-TR.">?</button></div></div>
      ${row('FuelEU Report', esc(x.erReference || info.erReference || ''))}${row('Reporting Period', esc(info.period))}
      ${row('FuelEU Report Status', esc(erDetailStatus(x.erStatus || info.erStatus)))}
      ${row('VR Date', `<input type="date" id="fvDate" value="${esc(x.vrDate || '')}">`, true)}
      ${row('VR Signatory', `<select id="fvSig">${opt(sigs, x.vrSignatory)}</select>`)}
      ${row('Standards used', `<input id="fvStd" maxlength="500" value="${esc(x.standardsUsed || '')}">`)}
      ${row('FuelEU lead auditor', `<input id="fvLead" maxlength="500" placeholder="${PH}" value="${esc(x.leadAuditor || '')}">`)}
      ${row('FuelEU auditors', `<input id="fvAud" maxlength="1000" placeholder="${PH}" value="${esc(x.auditors || '')}">`)}
      ${row('Observations', `<textarea id="fvObs" rows="3" maxlength="8000">${esc(x.observations || '')}</textarea>`)}
      <p class="er-create-error" id="fvErr" role="alert" hidden></p>
    </form>
    ${FEU_VR_TABS.map(([k, l]) => `<div class="vr-desc" data-vr-pane="${k}" hidden><label class="vr-desc-title" for="fv_${k}">${l}</label>
      <textarea id="fv_${k}" rows="12" maxlength="8000">${esc(x[k] || '')}</textarea></div>`).join('')}`,
    `<button type="button" class="btn" id="fvSave">Save</button><button type="button" class="btn" id="fvPrev"${(info.versions || []).length ? '' : ' disabled'}>Update from previous VR version</button>
     <button type="button" class="btn" id="fvClose">Close</button>`,
    { stacked: true, className: 'cfg-dialog vr-dialog' });
  const el = m.el;
  $('#fvClose', el).onclick = m.close;
  el.querySelectorAll('[data-vr-tab]').forEach(b => b.onclick = () => {
    el.querySelectorAll('[data-vr-tab]').forEach(y => y.classList.toggle('active', y === b));
    el.querySelectorAll('[data-vr-pane]').forEach(p => { p.hidden = p.dataset.vrPane !== b.dataset.vrTab; });
  });
  // Update from previous VR version: son sürümün alanlarını forma kopyalar
  $('#fvPrev', el).onclick = () => {
    const p = (info.versions || [])[0]; if (!p) return;
    $('#fvMp', el).value = p.mpReference || ''; $('#fvSig', el).value = p.vrSignatory || ''; $('#fvStd', el).value = p.standardsUsed || '';
    $('#fvLead', el).value = p.leadAuditor || ''; $('#fvAud', el).value = p.auditors || ''; $('#fvObs', el).value = p.observations || '';
    FEU_VR_TABS.forEach(([k]) => { $(`#fv_${k}`, el).value = p[k] || ''; });
    toast(`Fields updated from VR version ${p.version}`);
  };
  $('#fvMpOut', el).onchange = e => { $('#fvMp', el).disabled = e.target.checked; if (e.target.checked) $('#fvMp', el).value = ''; };
  if ($('#fvMpOut', el).checked) $('#fvMp', el).disabled = true;
  $('#fvSave', el).onclick = async () => {
    const err = $('#fvErr', el), val = s => $(s, el).value;
    // B16: FuelEU izleme planı sistemde yoksa "MP not in THETIS MRV" ile VR üretilebilir (çıkmaz kalmaz)
    const fvOut = $('#fvMpOut', el).checked;
    const body = { mpReference: fvOut ? null : val('#fvMp') || null, mpNotInThetis: fvOut, vrDate: val('#fvDate') || null, vrSignatory: val('#fvSig') || null,
      standardsUsed: val('#fvStd'), leadAuditor: val('#fvLead'), auditors: val('#fvAud'), observations: val('#fvObs'),
      ...Object.fromEntries(FEU_VR_TABS.map(([k]) => [k, val(`#fv_${k}`)])) };
    const miss = [[!body.mpReference && !body.mpNotInThetis, 'MP Reference'], [!body.vrDate, 'VR Date']].filter(([b]) => b).map(([, l]) => l);
    const showErr = t => { $('[data-vr-tab="part"]', el).click(); err.textContent = t; err.hidden = false; };
    if (miss.length) return showErr('Please fill in the mandatory fields: ' + miss.join(', '));
    try { await api.saveVerificationReport(reportId, body, v?.id); m.close(); toast(v ? 'Verification report version saved' : 'Verification report version generated'); onSaved(); }
    catch (e) { showErr((e && e.message) || 'The verification report could not be saved.'); }
  };
}

// ---- FuelEU "Energy GHG Intensity" (THETIS 10.2.2): değerler + Initial Compliance Balance in RP revision ----
async function feuDrawIcb(box, reportId, res, report) {
  if (!box) return;
  let info;
  try { info = await api.icb(reportId); }
  catch (e) { box.innerHTML = `<p role="alert">${esc((e && e.message) || 'The compliance balance could not be loaded.')}</p>`; return; }
  if (!box.isConnected) return;
  const e = res.eff || {};
  const ops = +(e.ops?.energyC || 0), sse = +(e.sse?.energyC || 0);
  const left = { ghgIntensity: +res.ghgie || 0, energyExclOps: (+(e.total?.energyC || 0)) - ops, energyRfnbo: +(e.rfnbo?.energyC || 0), energyOps: ops, energySse: sse };
  const calcIcb = Math.round((+res.cb || 0) * 100) / 100;
  const inp = info.inputs || {};
  const cur = { icb: inp.icb ?? calcIcb, bankedSurplus: inp.bankedSurplus ?? 0, advanceSurplus: inp.advanceSurplus ?? 0,
    penaltyYears: inp.penaltyYears ?? 0, nonCompliantPortCalls: inp.nonCompliantPortCalls ?? 0 };
  const dis = info.canEdit ? '' : ' disabled';
  const lrow = (l, v, u, d = 2) => `<tr><td>${l}</td><td class="n">${feuNum(v, d)}</td><td>${u}</td></tr>`;
  const rrow = (l, k, u, step = '0.01') => `<tr><td>${l}</td><td><input type="number" step="${step}" min="${k === 'icb' ? '' : '0'}" data-icb="${k}" value="${esc(cur[k])}"${dis}></td><td>${u}</td></tr>`;
  const T = 'm tonnes CO<sub>2</sub>eq';
  const list = info.versions || [];
  box.innerHTML = `<div class="feu-icb-grid">
      <table class="feu-icb-left">${lrow('GHG intensity of the energy used on board', left.ghgIntensity, 'gCO<sub>2</sub>eq/MJ')}
        ${lrow('Amount of the energy used excluding OPS', left.energyExclOps, 'GJ')}${lrow('Amount of the energy used from RFNBO', left.energyRfnbo, 'GJ')}
        ${lrow('Amount of the energy used from OPS', left.energyOps, 'GJ')}${lrow('Amount of the energy used from SSE', left.energySse, 'GJ')}</table>
      <table class="feu-icb-right">${rrow('Initial Compliance Balance', 'icb', T)}${rrow('Banked Surplus compliance', 'bankedSurplus', T)}
        ${rrow('Advance compliance surplus including aggravation', 'advanceSurplus', T)}
        ${rrow('Number of consecutive years with FuelEU Penalty for Compliance Balance', 'penaltyYears', '', '1')}
        ${rrow('Number of non-compliant Port Calls', 'nonCompliantPortCalls', '', '1')}</table></div>
    <div class="formbtns"><button type="button" class="btn" id="icbSave"${dis}>Save</button><button type="button" class="btn" id="icbReset"${dis}>Reset</button></div>
    <h4 class="feu-icb-title">Initial Compliance Balance in RP revision</h4>
    <div class="er-res"><table class="grid compact feu-icb-table">
      <thead><tr><th class="nosort" rowspan="2"></th><th class="nosort" rowspan="2">Date <span class="arrow">↓</span></th><th class="nosort" rowspan="2">Partial/Full Initial CB</th>
        <th class="nosort" rowspan="2">Reporting Period</th><th class="nosort" rowspan="2">Version</th><th class="nosort" rowspan="2">Status</th>
        <th class="nosort er-grp" colspan="3">Generated by</th><th class="nosort" rowspan="2">Observations</th></tr>
        <tr><th class="nosort">User</th><th class="nosort">Entity</th><th class="nosort">Entity name</th></tr></thead>
      <tbody>${list.length ? list.map((v, i) => `<tr><td class="act"><button type="button" class="actbtn split" data-icbv="${i}">Actions<i></i></button></td>
        <td>${esc(vrStamp(v.createdAt))}</td><td>${v.partial ? 'Partial ICB' : 'Full ICB'}</td><td>${esc(v.period)}</td><td>${v.version}</td><td>${esc(v.status)}</td>
        <td>${esc(v.createdBy)}</td><td>Verifier</td><td>${esc(v.entityName)}</td><td class="cfg-ellipsis" title="${esc(v.observations || '')}">${esc(v.observations || '')}</td></tr>`).join('')
        : '<tr><td colspan="10" class="none">No records found!</td></tr>'}</tbody></table>
      <div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a>
        <span class="right">${list.length ? `Displaying 1 - ${list.length} of ${list.length}` : 'No data to display'}</span></div></div>
    <div class="er-res"><button type="button" class="btn dark" id="icbGen"${info.canGenerate ? '' : ' disabled'}>Generate Initial Compliance Balance document version</button></div>`;
  const read = () => Object.fromEntries(Object.keys(cur).map(k => [k, +$(`[data-icb="${k}"]`, box).value || 0]));
  const reload = () => feuDrawIcb(box, reportId, res, report);
  $('#icbSave', box).onclick = async () => {
    try { await api.saveIcbInputs(reportId, read()); toast('Values saved'); reload(); } catch (err) { toast(err.message || 'The values could not be saved.'); }
  };
  $('#icbReset', box).onclick = async () => {
    try { await api.resetIcbInputs(reportId); toast('Values reset'); reload(); } catch (err) { toast(err.message || 'The values could not be reset.'); }
  };
  box.onclick = ev => {
    const b = ev.target.closest('[data-icbv]'); if (!b) return; ev.stopPropagation();
    const v = list[Number(b.dataset.icbv)];
    popup(b, '<div class="item" data-go="view">View</div>', () => {
      const w = modal('FEU Initial CB document version', `<div class="cfg-head icb-head">${field('Date', vrStamp(v.createdAt))}${field('Version', v.version)}
          ${field('Status', v.status)}${field('Responsibility', 'Verifier')}${field('Generated by', v.createdBy)}${field('Partial/Full', v.partial ? 'Partial ICB' : 'Full ICB')}</div>
        <table class="feu-icb-left">${lrow('GHG intensity of the energy used on board', v.ghgIntensity, 'gCO<sub>2</sub>eq/MJ')}${lrow('Amount of the energy used excluding OPS', v.energyExclOps, 'GJ')}
          ${lrow('Amount of the energy used from RFNBO', v.energyRfnbo, 'GJ')}${lrow('Amount of the energy used from OPS', v.energyOps, 'GJ')}${lrow('Amount of the energy used from SSE', v.energySse, 'GJ')}
          ${lrow('Initial Compliance Balance', v.icb, T)}${lrow('Banked Surplus compliance', v.bankedSurplus, T)}${lrow('Advance compliance surplus including aggravation', v.advanceSurplus, T)}
          ${lrow('Number of consecutive years with FuelEU Penalty', v.penaltyYears, '', 0)}${lrow('Number of non-compliant Port Calls', v.nonCompliantPortCalls, '', 0)}</table>
        <p>${esc(v.observations || '')}</p>`, '<button type="button" class="btn" id="icbVClose">Close</button>', { stacked: true, className: 'cfg-dialog' });
      $('#icbVClose', w.el).onclick = w.close;
    });
  };
  $('#icbGen', box).onclick = () => {
    if (!info.canGenerate) return;
    const me = CURRENT_ME?.fullName || CURRENT_ME?.userName || '';
    const w = modal('Generate FEU Initial CB document version', `<div class="cfg-head icb-head">
        ${field('Date', vrStamp(new Date().toISOString()))}${field('Version', (list.filter(v => v.reportId === reportId).reduce((n, v) => Math.max(n, v.version), 0)) + 1)}
        ${field('Status', 'Valid')}${field('Responsibility', 'Verifier')}${field('Generated by', me)}</div>
      <div class="cfg-row"><label for="icbObs">Observations</label><div><textarea id="icbObs" rows="3" maxlength="2000"></textarea></div></div>`,
      '<button type="button" class="btn" id="icbOk">Save</button><button type="button" class="btn" id="icbNo">Close</button>', { stacked: true, className: 'cfg-dialog icb-dialog' });
    $('#icbNo', w.el).onclick = w.close;
    $('#icbOk', w.el).onclick = async () => {
      try { await api.generateIcb(reportId, { ...left, ...read(), observations: $('#icbObs', w.el).value }); w.close(); toast('Initial Compliance Balance document version generated'); reload(); }
      catch (err) { toast(err.message || 'The Initial Compliance Balance could not be generated.'); }
    };
  };
}

// VR / DoC çıktısı (THETIS PDF düzeni) — yazdırma penceresinden PDF olarak kaydedilir
function vrPrint(info, v, kind) {
  const s = info.ship, c = info.company || {}, vf = info.verifier || {};
  const pair = (k, val) => `<tr><td class="k">${k}</td><td>${esc(val ?? '')}</td></tr>`;
  const block = (title, left, right) => `<h3>${title}</h3><div class="cols"><table>${left}</table><table>${right}</table></div>`;
  const addr = o => [o.address, [o.city, o.country].filter(Boolean).join(', ')].filter(Boolean).join(' · ');
  const head = `<div class="top">${vf.logo ? `<img src="${esc(vf.logo)}" alt="">` : '<span></span>'}<div class="vaddr">${esc(vf.name || '')}<br>${esc(vf.address || '')}<br>${esc([vf.city, vf.country].filter(Boolean).join(', '))}</div></div>`;
  const shipBlock = block('SHIP PARTICULARS', pair('IMO number', s.imo) + pair('Ship type', s.shipType), pair('Name', s.name) + pair('Flag', s.flag));
  const coBlock = block('COMPANY (ISM COMPANY)', pair('Name', c.name) + pair('Address', addr(c)), pair('Principal place of business', c.ppb) + pair('IMO company number', c.number));
  const vfBlock = block('VERIFIER', pair('Name', vf.name) + pair('Address', addr(vf)) + pair('Accreditation number', vf.accreditationNumber),
    pair('Principal place of business', vf.ppb) + pair('National accreditation body', vf.nab));
  const signed = (name, date) => `<div class="sig"><div>Signed</div><div class="line"></div><div>Name &nbsp; ${esc(name || '')}</div><div>Date &nbsp; ${esc(vrD(date))}</div></div>`;
  let body, title;
  if (kind === 'vr') {
    title = `${s.name} VERIFICATION REPORT`;
    body = `${head}<h1>${esc(title)}</h1><p class="c">In accordance with EU Regulation 2015/757 as amended</p>
      <p class="c">This Verification Report states that the ${esc(info.period)} Emission Report for ${esc(s.name)}, IMO ${esc(s.imo)},<br>has been found <b>${esc(VR_STATUS_LABEL[v.status])}</b>.</p>
      ${shipBlock}${coBlock}${vfBlock}
      ${block('REFERENCES', pair('Emission Report', v.erReference) + pair('Reporting Period', info.period) + pair('Standards used', v.standardsUsed),
        pair('Monitoring Plan', v.mpNotInThetis ? 'Not in MRV-TR' : v.mpReference))}
      <h3>DESCRIPTIVE ELEMENTS</h3>${VR_DESC.slice(1).map(([k, l]) => `<h4>${l}</h4><p class="t">${esc(v[k] || '')}</p>`).join('')}
      ${signed(v.vrSignatory, v.vrDate)}<div class="foot">${esc(s.name)} Verification Report, version ${v.version}, ${esc(vrD(localDay(v.createdAt)))}</div>`;
  } else {
    title = 'DOCUMENT OF COMPLIANCE';
    body = `${head}<h1>${title}</h1>
      <p class="c">This is to certify that the ship ${esc(s.name)} emissions report covering the reporting period ${esc(info.period)}<br>has been considered as satisfactory regarding the requirements of Regulation (EU) 2015/757</p>
      <p class="c">This document of compliance has been issued on ${esc(vrD(v.docIssueDate))}</p>
      <p class="c">This document of compliance is linked to emissions report ER ${esc(info.period)} ${esc((v.erReference || '').split(' / ')[0].replace('ER ', ''))} and is valid until ${esc(vrD(v.docExpiryDate))}</p>
      <p class="c">This document shall be kept on board the vessel from 30 June ${Number(info.period) + 1}</p>
      ${block('', pair('Issue date', vrD(v.docIssueDate)) + pair('Expiry date', vrD(v.docExpiryDate)) + pair('Issued by', v.docSignatory),
        pair('Reporting period', info.period) + pair('Emission Report', v.erReference) + pair('Verification Report', `Version ${v.version}, generated on ${vrD(localDay(v.createdAt))}`))}
      ${shipBlock}${coBlock}${signed(v.docSignatory, v.docIssueDate)}`;
  }
  // gerçek PDF belgesi (yazdırma penceresi değil)
  htmlPdf(body, kind === 'vr' ? `${s.name} — Verification Report v${v.version}` : `${s.name} — Document of Compliance`,
    kind === 'vr' ? `verification_report_revision_${v.version}` : `document_of_compliance_${v.version}`);
}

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
      <div><b><a href="${erDetailPath(r.id)}">${esc(r.shipName)}</a></b> · IMO ${esc(r.imo)} · ${esc(REGIME_LABEL[r.regime] || r.regime)} · ${esc(r.period)} · rev.${esc(r.revision)} · ${num(r.total)} t</div>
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
// Verification = doğrulayıcının GERÇEK rapor iş listesi (prototip sahte listesi yerine)
function renderSupport() {
  $('#view').innerHTML = `<section class="support-page"><div class="faq">${FAQ_ITEMS().map((f, i) => `
      <div class="faq-item${i === state.faqOpen ? ' open' : ''}">
        <div class="faq-q" data-i="${i}"><span>${esc(f.q)}</span><span class="faq-sign"></span></div>
        <div class="faq-a">${f.a}</div>
      </div>`).join('')}</div></section>`;
  document.querySelectorAll('.support-page .faq-q').forEach(q => q.onclick = () => {
    const i = +q.dataset.i;
    state.faqOpen = state.faqOpen === i ? -1 : i;
    renderSupport();
  });
  document.querySelectorAll('.support-page [data-info]').forEach(a => a.onclick = () => toast(a.dataset.info));
}
/* ===================== FİLOM › Harita (ayrı dal: arayuz-harita) ===================== */
// Yalnız ekran: sunucudaki mevcut uçlardan okur, hiçbir şey yazmaz. FİLOM'da Liste | Harita sekmeleri; harita sekmesinde gemi, dönem,
// sefer ve rapor süzgeci, solda harita, sağda sefer / uğrak kartı. Harita kütüphanesi (MapLibre) yalnız harita açılınca yüklenir.
// Altlık kendi sitemizden: Natural Earth 1:50m kara / deniz (sitenin güvenlik kuralı dış adrese bağlantıya izin vermez; internete
// kapalı sunucuda da çalışır). Yazılar HTML işaretlerle (yazı tipi dosyası gerekmez).
const mapStyle = () => ({
  version: 8,
  sources: { land: { type: 'geojson', data: new URL('/maps/land.json', location.origin).href, attribution: 'Natural Earth' } },
  layers: [
    { id: 'sea', type: 'background', paint: { 'background-color': '#cfe3ee' } },
    { id: 'land', type: 'fill', source: 'land', paint: { 'fill-color': '#f4f1ea', 'fill-outline-color': '#a9a397' } },
  ],
});
// UN/LOCODE verisinde koordinatı boş olan büyük limanlar (enlem, boylam). Kalıcı çözüm liman sözlüğünün sunucuda doldurulması
const MAP_PORT_FALLBACK = {
  BGVAR: [43.19, 27.92], EGPSD: [31.26, 32.30], ESALG: [36.13, -5.44], ESBCN: [41.35, 2.16], ESVLC: [39.44, -0.32], FIHEL: [60.16, 24.95],
  GBFXT: [51.95, 1.33], GBSOU: [50.90, -1.40], IEDUB: [53.35, -6.21], ITTRS: [45.64, 13.76], LTKLJ: [55.71, 21.12], LVRIX: [56.96, 24.10],
  MAPTM: [35.89, -5.50], PLGDN: [54.40, 18.67], SIKOP: [45.55, 13.73], TRALI: [38.80, 26.97], TRDRC: [40.75, 29.83], TRYAR: [40.76, 29.75],
};
// Sefer: aynı geminin art arda giden ayakları — bir ayağın varış limanı sonrakinin kalkış limanıysa ve gemi 3 gün içinde yeniden
// kalkmışsa tek sefer sayılır (aradaki liman ara uğraktır). Sistemde sefer numarası ve çok limanlı sefer kaydı yok; bu bir çıkarımdır
const SEFER_GAP_DAYS = 3;
let MAP_QUERY = new URLSearchParams();
let MAPS_VIEW = 'list';
let MAPS_MAP = null, MAPLIBRE = null, MAPS_EL = null, MAPS_DATA = null, MAPS_MARKERS = [];
// kara poligonları (deniz rotası için); yüklenemezse seferler düz çizgiyle çizilir
let MAPS_LAND = null;
// tab: 'voyages' (seferler) | 'calls' (liman ziyaretleri); port / pc: seçili liman ve liman ziyareti; lastPc: son incelenen satır;
// ready: açılış varsayılanları (gemi, dönem) uygulandı
// cmp: liman ziyaretinde beyan ile tank hesabının karşılaştırma ekranı açık
const MAPS_STATE = { imo: '', period: '', sefer: '', call: null, onlyCalls: false, tab: 'voyages', port: '', pc: '', lastPc: '', ready: false, cmp: false };
let MAPS_FILL = null, MAPS_FIT = '';
function closeMaps() { if (MAPS_MAP) MAPS_MAP.remove(); MAPS_MAP = null; MAPS_EL = null; MAPS_MARKERS = []; MAPS_FIT = ''; }
// Harita süzgeçleri adreste: geri tuşu, yenileme ve paylaşılan bağlantı aynı görünümü açar. Tıklama yalnız adresi yazar (pushState
// sayfayı yeniden çizmez); geri tuşu adresi değiştirince route() süzgeçleri buradan okur
function mapsWriteHash(push) {
  const q = new URLSearchParams({ view: 'map' });
  if (MAPS_STATE.tab === 'calls') q.set('tab', 'calls');
  if (MAPS_STATE.period) q.set('period', MAPS_STATE.period);
  q.set('imo', MAPS_STATE.imo || 'all');
  if (MAPS_STATE.tab === 'calls' && MAPS_STATE.port) q.set('port', MAPS_STATE.port);
  if (MAPS_STATE.tab === 'calls' && MAPS_STATE.pc) q.set('call', MAPS_STATE.pc);
  if (MAPS_STATE.tab === 'calls' && MAPS_STATE.pc && MAPS_STATE.cmp) q.set('cmp', '1');
  const hash = `#private/myfleet?${q}`;
  if (location.hash !== hash) history[push ? 'pushState' : 'replaceState'](null, '', hash);
}
function mapsReadHash() {
  if (MAP_QUERY.get('view') !== 'map') return;
  MAPS_VIEW = 'map';
  const imo = MAP_QUERY.get('imo');
  Object.assign(MAPS_STATE, { tab: MAP_QUERY.get('tab') === 'calls' ? 'calls' : 'voyages', imo: !imo || imo === 'all' ? '' : imo,
    period: MAP_QUERY.get('period') || MAPS_STATE.period, port: MAP_QUERY.get('port') || '', pc: MAP_QUERY.get('call') || '', ready: true,
    cmp: MAP_QUERY.get('cmp') === '1' && !!MAP_QUERY.get('call') });
}
const mapsLocale = () => { try { return localStorage.getItem('mrvLang') === 'en' ? 'en-GB' : 'tr-TR'; } catch (e) { return 'tr-TR'; } };
const mapsMonthName = ym => new Date(Date.UTC(+ym.slice(0, 4), +ym.slice(5, 7) - 1, 1)).toLocaleString(mapsLocale(), { month: 'long', year: 'numeric', timeZone: 'UTC' });
const mapsStamp = (d, t) => d ? new Date(`${String(d).slice(0, 10)}T${String(t || '00:00').slice(0, 5)}:00Z`) : null;
const mapsDT = x => x ? `${String(x.toISOString()).slice(8, 10)}.${String(x.toISOString()).slice(5, 7)} ${x.toISOString().slice(11, 16)}` : '—';
const mapsDay = x => x ? `${x.toISOString().slice(8, 10)}.${x.toISOString().slice(5, 7)}.${x.toISOString().slice(0, 4)}` : '';
const mapsDuration = ms => { const m = Math.max(0, Math.round(ms / 60000)); return `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, '0')} min`; };
const MAPS_ROLE = { dep: 'departure', call: 'port call', arr: 'arrival' };

// FİLOM görünüm geçişi (yalnız şirket): listede tablo başlığının solunda harita simgesi, haritada liste simgesi
const FV_ICON = {
  map: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 4 3 6.5V20l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/></svg>',
  list: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 6h11M9 12h11M9 18h11"/><path d="M4 6h.01M4 12h.01M4 18h.01"/></svg>',
};
const fleetViewIcon = k => CURRENT_ME?.workspace === 'Sirket'
  ? `<button type="button" class="fv-icon fv-${k}" data-fv="${k}" title="${k === 'map' ? 'Show on map' : 'Show as list'}" aria-label="${k === 'map' ? 'Show on map' : 'Show as list'}">${FV_ICON[k]}</button>` : '';
function bindFleetViewTabs() {
  document.querySelectorAll('[data-fv]').forEach(b => b.onclick = () => {
    if (MAPS_VIEW === b.dataset.fv) return;
    MAPS_VIEW = b.dataset.fv; closeMaps();
    // liste görünümünde adreste harita süzgeci kalmaz (yenilemede liste açılır)
    if (MAPS_VIEW === 'list' && location.hash !== '#private/myfleet') history.replaceState(null, '', '#private/myfleet');
    renderListPage('myfleet');
  });
}

// Şirketin gemilerinin seferleri (mevcut uçlar) ve limanların koordinatı (liman sözlüğü)
async function mapsVoyageData() {
  const ships = SHIPS.filter(s => s._imo);
  const lists = await Promise.all(ships.map(s => api.shipVoyages(s._imo).then(r => (r.voyages || []).map(v => ({ ...v, ship: s })))));
  const voyages = lists.flat();
  // onay bekleyen sefer taslakları (yalnız şirket): kayıtlı sefer değildir. Haritada kesikli çizilir ve liman kartında taslağın rıhtım
  // yakıtı tank hesabıyla onaydan önce karşılaştırılabilir. Onaylanınca taslak listeden düşer, kayıtlı sefer gelir
  const drafts = !CURRENT_ME || CURRENT_ME.workspace === 'Sirket'
    ? await api.voyageDrafts().then(r => (r.drafts || []).filter(d => d.status === 'Taslak')).catch(() => []) : [];
  for (const d of drafts) {
    const ship = ships.find(s => s._imo === d.imo);
    const f = k => d.fields.find(x => x.key === k)?.value ?? null;
    const at = k => f(k) ? [f(k).slice(0, 10), f(k).slice(11, 16)] : [null, null];
    const [dd, dt] = at('departureAt'), [ad, att] = at('arrivalAt'), [pd, pt] = at('portDepartureAt');
    if (!ship || !f('departurePort') || !f('arrivalPort') || !dd || !ad) continue;
    const draft = { id: d.id, voyageNo: d.voyageNo, ready: d.ready, berth: d.fields.find(x => x.key === 'berthFuel') || null };
    voyages.push({ id: `draft:${d.id}`, ship, voyageNo: d.voyageNo, departurePort: f('departurePort'), arrivalPort: f('arrivalPort'),
      departureDate: dd, departureTime: dt, arrivalDate: ad, arrivalTime: att, fuels: [], draft, draftPortDep: pd ? mapsStamp(pd, pt) : null });
    if (pd) voyages.push({ id: `draftstay:${d.id}`, ship, voyageNo: d.voyageNo, departurePort: f('arrivalPort'), arrivalPort: f('arrivalPort'),
      departureDate: pd, departureTime: pt, arrivalDate: ad, arrivalTime: att, draft,
      fuels: [{ category: 'Within port', fuelKey: 'MGO', mass: f('berthFuel') == null ? null : +f('berthFuel') }] });
  }
  const codes = [...new Set(voyages.flatMap(v => [v.departurePort, v.arrivalPort]).filter(Boolean))];
  const ports = new Map((await Promise.all(codes.map(c => api.port(c).catch(() => null)))).filter(Boolean).map(p => [p.locode, p]));
  const sefers = buildSefers(voyages);
  for (const s of sefers) s.mappable = s.calls.every(c => ports.has(c.code));   // bütün limanları sözlükte
  // en yeni sefer önde: açılış o seferin gemisi ve ayıyla gelir
  sefers.sort((a, b) => b.start - a.start);
  // tank ölçümleri ve ikmaller (liman ziyareti kartında beyan ile tank hesabının karşılaştırması); okunamazsa kart yalnız beyanı gösterir
  const stock = new Map(await Promise.all(ships.map(s => api.shipFuelStock(s._imo)
    .then(r => [s._imo, r]).catch(() => [s._imo, { soundings: [], bunkers: [] }]))));
  // sefer / liman kalışı kayıtlarına bağlı rapor bulguları (doğrulayıcının talebi): kayıt kimliğine göre
  const findings = new Map();
  for (const list of await Promise.all(ships.map(s => api.shipVoyageFindings(s._imo).then(r => r.findings || []).catch(() => []))))
    for (const f of list) (findings.get(f.finding.voyageId) || findings.set(f.finding.voyageId, []).get(f.finding.voyageId)).push(f);
  return { voyages, ports, sefers, calls: buildPortCalls(voyages), stock, findings };
}
// Liman ziyareti: geminin bir limana her varışı. Kalkışı, aynı geminin o limandan bir sonraki kalkışıdır; sonraki ayak başka limandan
// kalkıyorsa kalkış kaydı eksiktir, sonraki ayak hiç yoksa gemi hâlâ limandadır. Sistemde liman ziyareti kaydı yok; bu bir çıkarımdır
function buildPortCalls(voyages) {
  const byShip = new Map();
  for (const v of voyages) (byShip.get(v.ship._imo) || byShip.set(v.ship._imo, []).get(v.ship._imo)).push(v);
  const calls = [];
  for (const list of byShip.values()) {
    const stays = list.filter(isPortEmission);
    const legs = list.filter(v => !isPortEmission(v) && v.departurePort && v.arrivalPort && v.departurePort !== v.arrivalPort)
      .map(v => ({ v, dep: mapsStamp(v.departureDate, v.departureTime), arr: mapsStamp(v.arrivalDate, v.arrivalTime) }))
      .filter(l => l.arr).sort((a, b) => a.dep - b.dep);
    legs.forEach((leg, i) => {
      const next = legs[i + 1];
      const out = next && next.v.departurePort === leg.v.arrivalPort && next.dep >= leg.arr ? next : null;
      calls.push({ key: String(leg.v.id), ship: leg.v.ship, code: leg.v.arrivalPort, from: leg.v.departurePort, fromDep: leg.dep, arr: leg.arr,
        dep: out ? out.dep : leg.v.draftPortDep || null, to: out ? out.v.arrivalPort : null, toArr: out ? out.arr : null, last: !next, stays,
        voyageNo: leg.v.voyageNo || '', draft: leg.v.draft || null });
    });
  }
  return calls.sort((a, b) => a.arr - b.arr);
}
// dönemle örtüşen ziyaret: dönem bitmeden varmış ve dönem başladıktan sonra kalkmış (ya da hâlâ limanda); dönem UTC ay veya yıl
const mapsBounds = p => p.length === 4 ? [Date.UTC(+p, 0, 1), Date.UTC(+p + 1, 0, 1)]
  : [Date.UTC(+p.slice(0, 4), +p.slice(5, 7) - 1, 1), Date.UTC(+p.slice(0, 4), +p.slice(5, 7), 1)];
const callInPeriod = (c, p) => {
  if (!p) return true;
  const [a, b] = mapsBounds(p);
  return c.arr < b && (c.dep ? c.dep >= a : c.last || c.arr >= a);
};
const mapsPortName = c => MAPS_DATA?.ports.get(c)?.name || c;
const mapsCallsInView = () => (MAPS_DATA?.calls || []).filter(c => (!MAPS_STATE.imo || c.ship._imo === MAPS_STATE.imo) && callInPeriod(c, MAPS_STATE.period));
function buildSefers(voyages) {
  const byShip = new Map();
  for (const v of voyages) (byShip.get(v.ship._imo) || byShip.set(v.ship._imo, []).get(v.ship._imo)).push(v);
  const sefers = [];
  for (const list of byShip.values()) {
    const stays = list.filter(isPortEmission);
    const legs = list.filter(v => !isPortEmission(v) && v.departurePort && v.arrivalPort && v.departurePort !== v.arrivalPort)
      .map(v => ({ v, dep: mapsStamp(v.departureDate, v.departureTime), arr: mapsStamp(v.arrivalDate, v.arrivalTime) }))
      .sort((a, b) => a.dep - b.dep);
    let cur = null;
    for (const leg of legs) {
      const prev = cur?.legs[cur.legs.length - 1];
      const gap = prev ? (leg.dep - prev.arr) / 864e5 : Infinity;
      // taslak ayak kayıtlı ayaklarla aynı sefere bağlanmaz (onaylanmamış veri kayıtlı seferin parçası gibi görünmesin)
      if (prev && !leg.v.draft && !prev.v.draft && leg.v.departurePort === prev.v.arrivalPort && gap >= 0 && gap <= SEFER_GAP_DAYS) cur.legs.push(leg);
      else { cur = { ship: leg.v.ship, legs: [leg], stays }; sefers.push(cur); }
    }
  }
  for (const s of sefers) {
    const L = s.legs, n = L.length;
    s.id = L[0].v.id; s.draft = L[0].v.draft || null;
    s.start = L[0].dep; s.end = L[n - 1].arr;
    s.calls = [{ code: L[0].v.departurePort, role: 'dep', arr: null, dep: L[0].dep }];
    for (let i = 1; i < n; i++) s.calls.push({ code: L[i].v.departurePort, role: 'call', arr: L[i - 1].arr, dep: L[i].dep });
    s.calls.push({ code: L[n - 1].v.arrivalPort, role: 'arr', arr: L[n - 1].arr, dep: null });
    s.months = new Set(L.flatMap(l => [l.dep, l.arr]).filter(Boolean).map(d => d.toISOString().slice(0, 7)));
  }
  return sefers;
}
const mapsInPeriod = (s, period) => !period || (period.length === 4 ? [...s.months].some(m => m.startsWith(period)) : s.months.has(period));

async function renderFleetMapView() {
  closeMaps();
  $('#view').innerHTML = messageBoardHtml('myfleet') + `<section class="maps-page">
      <form class="maps-filters" id="mapsFilters">
        <div><label for="mapsShip">Ship</label><select id="mapsShip"></select><small>Ship name or IMO no</small></div>
        <div><label for="mapsPeriod">Period</label><select id="mapsPeriod"></select><small id="mapsRange"></small></div>
        <div id="mapsSeferBox"><label for="mapsSefer">Voyage</label><select id="mapsSefer"></select></div>
        <div id="mapsReportBox"><label for="mapsReport">Report</label><select id="mapsReport"></select></div>
        <div id="mapsPortBox" hidden><label for="mapsPort">Port</label><select id="mapsPort"></select></div>
        <div class="maps-actions"><button type="submit" class="btn dark">Apply</button><button type="button" class="btn" id="mapsClear">Clear</button></div>
      </form>
      <div class="maps-body">
        <div class="maps-left">${fleetViewIcon('list')}
          <div class="maps-wrap">
            <div class="maps-canvas" id="mapsCanvas"><p class="maps-note" id="mapsStatus">Loading map…</p></div>
            <p class="maps-info" id="mapsInfo"></p>
            <label class="maps-only" id="mapsOnlyBox"><input type="checkbox" id="mapsOnly"${MAPS_STATE.onlyCalls ? ' checked' : ''}> Port calls only</label>
          </div>
          <div class="maps-legend" id="mapsLegend"></div>
          <p class="maps-missing" id="mapsMissing" hidden></p>
        </div>
        <aside class="maps-side">
          <div class="maps-tabs">${[['voyages', 'Voyages'], ['calls', 'Port calls']].map(([k, l]) => `<button type="button" data-mt="${k}">${l}</button>`).join('')}</div>
          <div class="maps-panel" id="mapsPanel"></div>
        </aside>
      </div>
      <div class="maps-compare" id="mapsCompare" hidden></div>
    </section>`;
  bindMessageBoard('myfleet'); bindFleetViewTabs();
  const el = MAPS_EL = $('.maps-page'), box = $('#mapsCanvas', el);
  mapsChrome();
  const gl = document.createElement('canvas').getContext('webgl2') || document.createElement('canvas').getContext('webgl');
  if (!gl) { $('#mapsStatus', el).textContent = 'The map cannot be shown in this browser (WebGL is not available).'; return; }
  try {
    const [lib, workerUrl] = await Promise.all([import('maplibre-gl').then(m => m.default || m),
      import('maplibre-gl/dist/maplibre-gl-worker.mjs?worker&url').then(m => m.default), import('maplibre-gl/dist/maplibre-gl.css')]);
    lib.setWorkerUrl(workerUrl);   // paketlenmiş worker (yoksa kütüphane olmayan bir dosyayı arar)
    MAPLIBRE = lib;
  } catch (e) { $('#mapsStatus', el).textContent = 'The map could not be loaded. Check your connection and try again.'; return; }
  if (MAPS_EL !== el) return;   // bu arada sayfadan çıkıldı
  box.innerHTML = '';
  const map = MAPS_MAP = new MAPLIBRE.Map({ container: box, style: mapStyle(), center: [20, 40], zoom: 3, minZoom: 1, renderWorldCopies: false,
    attributionControl: { compact: false } });
  map.addControl(new MAPLIBRE.NavigationControl({ showCompass: false }), 'top-left');
  try {
    [MAPS_DATA, MAPS_LAND] = await Promise.all([MAPS_DATA || mapsVoyageData(),
      MAPS_LAND || loadLand(new URL('/maps/land.json', location.origin).href).catch(() => null)]);
  }
  catch (e) { box.insertAdjacentHTML('beforeend', `<p class="maps-note maps-error">${esc((e && e.message) || 'The voyages could not be loaded.')}</p>`); return; }
  if (MAPS_MAP !== map) return;
  // açılış: ilk seferi olan gemi ve onun en son ayı
  // açılış: limanları sözlükte olan en yeni seferin gemisi ve ayı
  const first = MAPS_DATA.sefers.find(s => s.mappable) || MAPS_DATA.sefers[0];
  // adresten gelen süzgeç varsa (geri tuşu, yenileme) açılış varsayılanı uygulanmaz
  if (!MAPS_STATE.ready) { if (!MAPS_STATE.imo) MAPS_STATE.imo = first?.ship._imo || ''; MAPS_STATE.ready = true; }
  if (!MAPS_STATE.period) MAPS_STATE.period = first ? first.start.toISOString().slice(0, 7) : String(new Date().getFullYear());
  if (MAPS_STATE.pc && !MAPS_DATA.calls.some(c => c.key === MAPS_STATE.pc)) MAPS_STATE.pc = '';
  const fill = MAPS_FILL = () => {
    const ships = SHIPS.filter(s => s._imo);
    $('#mapsShip', el).innerHTML = '<option value="">All ships</option>' + ships.map(s => `<option value="${esc(s._imo)}"${s._imo === MAPS_STATE.imo ? ' selected' : ''}>${esc(s.name)} · IMO ${esc(s._imo)}</option>`).join('');
    const mine = MAPS_DATA.sefers.filter(s => !MAPS_STATE.imo || s.ship._imo === MAPS_STATE.imo);
    const myCalls = MAPS_DATA.calls.filter(c => !MAPS_STATE.imo || c.ship._imo === MAPS_STATE.imo);
    const months = [...new Set([...mine.flatMap(s => [...s.months]), ...myCalls.map(c => c.arr.toISOString().slice(0, 7))])].sort().reverse();
    const years = [...new Set(months.map(m => m.slice(0, 4)))];
    const opts = [...years.map(y => [y, `${y} (${i18n('Whole year')})`]), ...months.map(m => [m, mapsMonthName(m)])];
    if (!opts.some(([v]) => v === MAPS_STATE.period)) opts.unshift([MAPS_STATE.period, MAPS_STATE.period.length === 4 ? MAPS_STATE.period : mapsMonthName(MAPS_STATE.period)]);
    $('#mapsPeriod', el).innerHTML = opts.map(([v, l]) => `<option value="${v}"${v === MAPS_STATE.period ? ' selected' : ''}>${esc(l)}</option>`).join('');
    const p = MAPS_STATE.period, from = p.length === 4 ? `01.01.${p}` : `01.${p.slice(5, 7)}.${p.slice(0, 4)}`;
    const to = p.length === 4 ? `31.12.${p}` : `${new Date(Date.UTC(+p.slice(0, 4), +p.slice(5, 7), 0)).getUTCDate()}.${p.slice(5, 7)}.${p.slice(0, 4)}`;
    $('#mapsRange', el).textContent = `${from} – ${to} (UTC)`;
    const inP = mine.filter(s => mapsInPeriod(s, p));
    $('#mapsSefer', el).innerHTML = '<option value="">All voyages</option>' + inP.map(s => `<option value="${esc(s.id)}"${s.id === MAPS_STATE.sefer ? ' selected' : ''}>${esc(mapsSeferLabel(s))}</option>`).join('');
    const ship = ships.find(s => s._imo === MAPS_STATE.imo);
    const reps = ship ? [...(ship._ers || []).map(r => ['MRV', r]), ...(ship._feus || []).map(r => ['FuelEU', r])] : [];
    $('#mapsReport', el).innerHTML = '<option value="">—</option>' + reps.map(([k, r]) => `<option value="${esc(r.id)}" data-year="${esc(r.period)}">${esc(`${k} ${r.period} · ${erDetailStatus(r.status)}`)}</option>`).join('');
    // liman süzgeci: seçili gemi ve dönemde ziyaret edilen limanlar
    const codes = [...new Set(mapsCallsInView().map(c => c.code))].sort((a, b) => mapsPortName(a).localeCompare(mapsPortName(b)));
    if (MAPS_STATE.port && !codes.includes(MAPS_STATE.port)) codes.unshift(MAPS_STATE.port);
    $('#mapsPort', el).innerHTML = `<option value="">${esc(i18n('All ports'))}</option>` + codes.map(c =>
      `<option value="${esc(c)}"${c === MAPS_STATE.port ? ' selected' : ''}>${esc(mapsPortName(c))} (${esc(c)})</option>`).join('');
    const calls = MAPS_STATE.tab === 'calls';
    $('#mapsSeferBox', el).hidden = calls; $('#mapsReportBox', el).hidden = calls; $('#mapsPortBox', el).hidden = !calls;
  };
  const read = () => {
    MAPS_STATE.imo = $('#mapsShip', el).value; MAPS_STATE.period = $('#mapsPeriod', el).value; MAPS_STATE.sefer = $('#mapsSefer', el).value; MAPS_STATE.call = null;
    MAPS_STATE.port = $('#mapsPort', el).value; MAPS_STATE.pc = '';
  };
  $('#mapsShip', el).onchange = () => { MAPS_STATE.imo = $('#mapsShip', el).value; MAPS_STATE.sefer = ''; fill(); };
  $('#mapsPeriod', el).onchange = () => { MAPS_STATE.period = $('#mapsPeriod', el).value; MAPS_STATE.sefer = ''; fill(); };
  $('#mapsReport', el).onchange = e => { const y = e.target.selectedOptions[0]?.dataset.year; if (y) { MAPS_STATE.period = String(y); MAPS_STATE.sefer = ''; fill(); } };
  $('#mapsFilters', el).onsubmit = e => { e.preventDefault(); read(); mapsWriteHash(true); drawFleetMap(); };
  $('#mapsClear', el).onclick = () => {
    Object.assign(MAPS_STATE, { imo: '', period: '', sefer: '', call: null, onlyCalls: false, port: '', pc: '', lastPc: '', ready: false, cmp: false });
    MAPS_DATA = null; renderFleetMapView();
  };
  $('#mapsOnly', el).onchange = e => { MAPS_STATE.onlyCalls = e.target.checked; drawFleetMap(); };
  // Seferler | Liman ziyaretleri: aynı harita, iki görünüm
  el.querySelectorAll('[data-mt]').forEach(b => b.onclick = () => {
    if (MAPS_STATE.tab === b.dataset.mt) return;
    Object.assign(MAPS_STATE, { tab: b.dataset.mt, pc: '', call: null, cmp: false });
    MAPS_FIT = ''; fill(); mapsChrome(); mapsWriteHash(true); drawFleetMap();
  });
  fill();
  if (!map.loaded()) await new Promise(resolve => map.once('load', resolve));
  if (MAPS_MAP === map) drawFleetMap();
}
function mapsSeferLabel(s) {
  const name = c => MAPS_DATA.ports.get(c)?.name || c;
  return `${name(s.calls[0].code)} → ${name(s.calls[s.calls.length - 1].code)} · ${mapsDay(s.start)}`;
}

function drawFleetMap() {
  const map = MAPS_MAP, data = MAPS_DATA;
  if (!map || !data) return;
  const at = code => {
    const p = data.ports.get(code);
    if (p && p.latitude != null && p.longitude != null) return [+p.longitude, +p.latitude];
    const f = MAP_PORT_FALLBACK[code];
    return p && f ? [f[1], f[0]] : null;
  };
  const name = c => data.ports.get(c)?.name || c;
  const inP = data.sefers.filter(s => (!MAPS_STATE.imo || s.ship._imo === MAPS_STATE.imo) && mapsInPeriod(s, MAPS_STATE.period));
  const sel = inP.find(s => s.id === MAPS_STATE.sefer) || null;
  MAPS_MARKERS.forEach(m => m.remove()); MAPS_MARKERS = [];
  for (const id of ['otherDraft', 'sel', 'other']) { if (map.getLayer(id)) map.removeLayer(id); if (map.getSource(id)) map.removeSource(id); }
  if (MAPS_STATE.tab === 'calls') { drawPortCallMap(at); mapsWriteHash(false); return; }
  MAPS_FIT = ''; mapsShowCompare(null);
  const missing = new Set(), bounds = [];
  const ports = s => s.calls.map(c => at(c.code) || (missing.add(c.code), null)).filter(Boolean);
  // her ayak deniz üzerinden (yaklaşık rota); ayaklar uç uca eklenir
  const legsOf = s => { const p = ports(s); return p.slice(1).map((b, i) => seaRoute(MAPS_LAND, p[i], b)); };
  const path = s => legsOf(s).reduce((all, leg, i) => all.concat(i ? leg.slice(1) : leg), []);
  const warn = s => mapsSeferFindings(s).some(f => f.finding.status === 'Open');
  const warnPorts = new Set(inP.flatMap(s => mapsSeferWarnPorts(s)));
  // seçili sefer yoksa dönemin bütün seferleri lacivert; seçiliyken diğerleri gri. Doğrulayıcı talebi açık olan sefer kırmızı
  const others = inP.filter(s => s !== sel);
  map.addSource('other', { type: 'geojson', data: { type: 'FeatureCollection', features: others.map(s => ({ type: 'Feature', geometry: { type: 'LineString', coordinates: path(s) }, properties: { warn: warn(s), draft: !!s.draft } })) } });
  // taslak sefer: mor kesikli (onay bekliyor; kayıtlı sefer değil)
  map.addLayer({ id: 'otherDraft', type: 'line', source: 'other', filter: ['==', ['get', 'draft'], true], layout: { 'line-join': 'round' },
    paint: { 'line-color': '#6a4c93', 'line-width': sel ? 1.6 : 2.2, 'line-dasharray': [2, 2], 'line-opacity': sel ? 0.7 : 0.95 } });
  map.addLayer({ id: 'other', type: 'line', source: 'other', filter: ['!=', ['get', 'draft'], true], layout: { 'line-join': 'round', 'line-cap': 'round' },
    paint: { 'line-color': ['case', ['get', 'warn'], '#c62828', sel ? '#8a97a0' : '#2f5f7a'], 'line-width': sel ? 1.4 : 2,
      'line-dasharray': sel ? [3, 3] : [1, 0], 'line-opacity': sel ? 0.8 : 0.85 } });
  const marker = (pos, html, cls, onClick) => {
    const el = document.createElement('div'); el.className = `maps-mk ${cls}`; el.innerHTML = html;
    if (onClick) { el.style.cursor = 'pointer'; el.onclick = onClick; }
    MAPS_MARKERS.push(new MAPLIBRE.Marker({ element: el, anchor: 'left', offset: [-7, 0] }).setLngLat(pos).addTo(map));
  };
  const selCodes = new Set(sel ? sel.calls.map(c => c.code) : []);
  const otherCodes = [...new Set(others.flatMap(s => s.calls.map(c => c.code)))].filter(c => !selCodes.has(c));
  const warnMk = c => warnPorts.has(c) ? `<em class="mk-warn" title="${esc(i18n('Verifier request'))}">!</em>` : '';
  for (const c of otherCodes) {
    const p = at(c); if (!p) continue;
    // seçim yokken limanın dönemdeki rolleri (kalkış / ara uğrak / varış) renkli simgelerle
    const roles = sel ? [] : ['dep', 'call', 'arr'].filter(r => others.some(s => s.calls.some(x => x.code === c && x.role === r)));
    marker(p, `${roles.length ? roles.map(r => `<i class="mk mk-${r}" title="${esc(i18n(MAPS_ROLE[r]))}"></i>`).join('') : '<i class="mk mk-other"></i>'}${warnMk(c)}<span>${esc(name(c))}</span>`,
      sel ? 'other' : 'role');
    if (!sel) bounds.push(p);
  }
  if (sel) {
    const legs = legsOf(sel), selWarn = warn(sel);
    if (!MAPS_STATE.onlyCalls) {
      map.addSource('sel', { type: 'geojson', data: { type: 'Feature', geometry: { type: 'LineString', coordinates: path(sel) }, properties: {} } });
      map.addLayer({ id: 'sel', type: 'line', source: 'sel', layout: { 'line-join': 'round', 'line-cap': 'round' },
        paint: { 'line-color': selWarn ? '#c62828' : sel.draft ? '#6a4c93' : '#0b3d58', 'line-width': 2.8, ...(sel.draft ? { 'line-dasharray': [2, 1.5] } : {}) } });
      // yön okları: her ayağın rota uzunluğunun ortasında, o noktadaki yönde (Mercator'da açı)
      const merc = ([lon, lat]) => [lon, Math.log(Math.tan(Math.PI / 4 + lat * Math.PI / 360)) * 180 / Math.PI];
      for (const leg of legs) {
        const m = leg.map(merc), len = m.slice(1).map((b, i) => Math.hypot(b[0] - m[i][0], b[1] - m[i][1]));
        let half = len.reduce((t, x) => t + x, 0) / 2, i = 0;
        while (i < len.length - 1 && half > len[i]) half -= len[i++];
        const a = m[i], b = m[i + 1], f = len[i] ? half / len[i] : 0.5;
        const bearing = Math.atan2(b[0] - a[0], b[1] - a[1]) * 180 / Math.PI;
        const el = document.createElement('div'); el.className = `maps-arrow${selWarn ? ' warn' : sel.draft ? ' draft' : ''}`;
        MAPS_MARKERS.push(new MAPLIBRE.Marker({ element: el, rotation: bearing, rotationAlignment: 'map' })
          .setLngLat([leg[i][0] + (leg[i + 1][0] - leg[i][0]) * f, leg[i][1] + (leg[i + 1][1] - leg[i][1]) * f]).addTo(map));
      }
    }
    const selWarnPorts = new Set(mapsSeferWarnPorts(sel));
    sel.calls.forEach((c, i) => {
      if (MAPS_STATE.onlyCalls && c.role !== 'call') return;
      const p = at(c.code); if (!p) return;
      marker(p, `<i class="mk mk-${c.role}"></i>${selWarnPorts.has(c.code) ? `<em class="mk-warn" title="${esc(i18n('Verifier request'))}">!</em>` : ''}<span>${esc(name(c.code))} · ${esc(i18n(MAPS_ROLE[c.role]))}</span>`,
        `role${MAPS_STATE.call === i ? ' on' : ''}`, () => { MAPS_STATE.call = i; drawFleetMap(); });
      bounds.push(p);
    });
    for (const leg of legs) bounds.push(...leg);
  } else for (const s of inP) bounds.push(...path(s));
  if (bounds.length) {
    const lon = bounds.map(x => x[0]), lat = bounds.map(x => x[1]);
    map.fitBounds([[Math.min(...lon), Math.min(...lat)], [Math.max(...lon), Math.max(...lat)]], { padding: { top: 60, bottom: 60, left: 60, right: 160 }, maxZoom: 7, duration: 0 });
  }
  const miss = [...missing].filter(Boolean), note = $('#mapsMissing');
  if (note) { note.hidden = !miss.length; note.textContent = miss.length ? `Not on the map (no coordinates): ${miss.join(', ')}` : ''; }
  renderMapsPanel(inP, sel);
  mapsWriteHash(false);
}

// sekmeye göre harita üstü not, lejant ve "Yalnız uğraklar" kutusu
function mapsChrome() {
  const el = MAPS_EL; if (!el) return;
  const calls = MAPS_STATE.tab === 'calls';
  el.querySelectorAll('[data-mt]').forEach(b => b.classList.toggle('active', b.dataset.mt === MAPS_STATE.tab));
  $('#mapsOnlyBox', el).hidden = calls;
  $('#mapsInfo', el).textContent = i18n(calls ? 'Each circle is a port; the number is its port calls in the period. Click a port to filter the list.'
    : 'The lines are drawn over sea between the ports in the records (approximate route). The actual track, live position and sailed distance are not in this version.');
  $('#mapsLegend', el).innerHTML = calls
    ? `<span><i class="mk mk-count"></i>${esc(i18n('Number of port calls'))}</span><span><i class="mk mk-count on"></i>${esc(i18n('Selected port'))}</span>`
      + `<span><i class="mk mk-count warn"></i>${esc(i18n('Port call with an open verifier request'))}</span>`
    : `<span><i class="mk mk-dep"></i>${esc(i18n('Departure'))}</span><span><i class="mk mk-call"></i>${esc(i18n('Intermediate port call'))}</span>`
      + `<span><i class="mk mk-arr"></i>${esc(i18n('Arrival'))}</span>`
      + `<span><i class="ln ln-sel"></i>${esc(i18n('Selected voyage'))}</span><span><i class="ln ln-other"></i>${esc(i18n('Other voyages of the period'))}</span>`
      + `<span><i class="ln ln-warn"></i><em class="mk-warn">!</em>${esc(i18n('Voyage with an open verifier request'))}</span>`
      + `<span><i class="ln ln-draft"></i>${esc(i18n('Voyage draft (awaiting approval)'))}</span>`;
}

// Liman ziyaretleri görünümü: her liman bir daire, içinde dönemdeki ziyaret sayısı. Daireye tıklamak veri istemez; listeyi o limana
// süzer ve adresi yazar (ikinci tıklama süzgeci kaldırır)
function drawPortCallMap(at) {
  const map = MAPS_MAP, all = mapsCallsInView();
  const pc = all.find(c => c.key === MAPS_STATE.pc) || null;
  const byPort = new Map();
  for (const c of all) (byPort.get(c.code) || byPort.set(c.code, []).get(c.code)).push(c);
  const bounds = [], missing = [];
  for (const [code, list] of byPort) {
    const p = at(code);
    if (!p) { missing.push(code); continue; }
    const el = document.createElement('div');
    el.className = `maps-pc${code === MAPS_STATE.port || code === pc?.code ? ' on' : ''}${list.some(c => mapsCallFindings(c).some(f => f.finding.status === 'Open')) ? ' warn' : ''}`;
    el.innerHTML = `<b>${list.length}</b><span>${esc(mapsPortName(code))}</span>`;
    el.title = `${mapsPortName(code)} (${code}) · ${list.length} ${i18n('port calls')}`;
    el.onclick = () => {
      Object.assign(MAPS_STATE, { port: MAPS_STATE.port === code ? '' : code, pc: '' });
      MAPS_FILL?.(); mapsWriteHash(true); drawFleetMap();
    };
    MAPS_MARKERS.push(new MAPLIBRE.Marker({ element: el, anchor: 'left', offset: [-11, 0] }).setLngLat(p).addTo(map));
    bounds.push(p);
  }
  // harita yalnız gemi ya da dönem değişince yeniden ortalanır; limana tıklamak görünümü yerinde bırakır
  const fitKey = `${MAPS_STATE.imo}|${MAPS_STATE.period}`;
  if (bounds.length && MAPS_FIT !== fitKey) {
    const lon = bounds.map(x => x[0]), lat = bounds.map(x => x[1]);
    map.fitBounds([[Math.min(...lon), Math.min(...lat)], [Math.max(...lon), Math.max(...lat)]], { padding: { top: 60, bottom: 60, left: 60, right: 160 }, maxZoom: 7, duration: 0 });
    MAPS_FIT = fitKey;
  }
  const note = $('#mapsMissing');
  if (note) { note.hidden = !missing.length; note.textContent = missing.length ? `Not on the map (no coordinates): ${missing.join(', ')}` : ''; }
  renderPortCallPanel(all, pc);
}

// ton, bir ondalık, arayüz diline göre (9,0 / 9.0)
const mapsT = n => Number(n).toLocaleString(mapsLocale(), { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const mapsHM = d => d.toISOString().slice(11, 16);
// Tank hesabı (MDO/MGO): varıştan önceki son ölçüm (en çok 24 saat önce) + iki ölçüm arasındaki ikmaller − kalkıştan sonraki ilk
// ölçüm (en çok 24 saat sonra). Ölçümlerden biri yoksa hesap yapılmaz
function mapsTankCalc(c) {
  const st = MAPS_DATA?.stock?.get(c.ship._imo);
  if (!st || !c.dep) return null;
  const day = 864e5;
  const s = (st.soundings || []).filter(x => x.fuelKey === 'MDO').map(x => ({ ...x, t: new Date(x.measuredAt) })).sort((a, b) => a.t - b.t);
  const before = s.filter(x => x.t <= c.arr && c.arr - x.t <= day).pop();
  const after = s.find(x => x.t >= c.dep && x.t - c.dep <= day);
  if (!before || !after) return null;
  const bunkers = (st.bunkers || []).filter(b => b.fuelKey === 'MDO').map(b => ({ ...b, t: new Date(b.deliveredAt) }))
    .filter(b => b.t >= before.t && b.t <= after.t);
  const used = +before.robTonnes + bunkers.reduce((t, b) => t + +b.massTonnes, 0) - +after.robTonnes;
  return { before, after, bunkers, used };
}
// Kayıtları karşılaştır: haritanın yerine tam genişlikte beyan | tank hesabı | zaman şeridi. Ekran yalnız gösterir; "hata" ya da
// "düzelt" yargısı yoktur ve beyan edilen miktar değişmez
function mapsShowCompare(x) {
  const el = MAPS_EL; if (!el) return;
  const box = $('#mapsCompare', el), body = $('.maps-body', el);
  if (!box || !body) return;
  if (!x) {
    if (!box.hidden) { box.hidden = true; box.innerHTML = ''; body.hidden = false; el.classList.remove('cmp-on'); MAPS_MAP?.resize(); }
    return;
  }
  const { c, decl, tank, extra } = x;
  const st = decl.stays[0], fuelRow = (st.fuels || [])[0] || {};
  // şerit aralığı: iki kaydın kapsadığı süre, başta ve sonda birer saat pay (tam saate yuvarlanmış)
  const hour = 36e5;
  const lo = Math.floor(Math.min(tank.before.t, decl.from) / hour) * hour - hour;
  const hi = Math.ceil(Math.max(tank.after.t, decl.to) / hour) * hour + hour;
  const pct = t => `${((t - lo) / (hi - lo) * 100).toFixed(3)}%`;
  const span = (a, b, cls) => `<i class="${cls}" style="left:${pct(a)};width:calc(${pct(b)} - ${pct(a)})"></i>`;
  const ticks = []; for (let t = lo; t <= hi; t += 2 * hour) ticks.push(t);
  const tankSegs = [
    tank.before.t < decl.from ? span(tank.before.t, decl.from, 'cmp-out') : '',
    span(Math.max(tank.before.t, decl.from), Math.min(tank.after.t, decl.to), 'cmp-in'),
    tank.after.t > decl.to ? span(decl.to, tank.after.t, 'cmp-out') : '',
  ].join('');
  const pin = (t, label, cls) => `<span class="cmp-pin ${cls}" style="left:${pct(t)}"><em>${label}</em></span>`;
  box.innerHTML = `<div class="cmp-head">
      <button type="button" class="maps-back" data-cmpback>‹ ${esc(i18n('Back to port call card'))}</button>
      <h3 class="maps-ph">${esc(i18n('Compare records'))}</h3>
      <p class="maps-sub">${esc(c.ship.name)} · IMO ${esc(c.ship._imo)} · ${esc(mapsPortName(c.code))} (${esc(c.code)}) · ${mapsDay(c.arr)}${c.voyageNo ? ` · ${esc(c.voyageNo)}` : ''}</p>
    </div>
    <div class="cmp-cols">
      <section class="cmp-card cmp-decl">
        <h4>${esc(i18n('Declared · port emissions record'))}</h4>
        <div class="cmp-big">${mapsT(decl.fuel)} t</div>
        <dl class="maps-kv">
          <dt>${esc(i18n('Covers (UTC)'))}</dt><dd><b>${mapsDT(decl.from)} – ${mapsDT(decl.to)}</b> · <span>${esc(mapsDuration(decl.to - decl.from))}</span></dd>
          <dt>${esc(i18n('Fuel'))}</dt><dd>MDO/MGO</dd>
          <dt>${esc(i18n('Port activity'))}</dt><dd>${esc(i18n(fuelRow.portActivity || st.portActivity || 'At berth'))}</dd>
          <dt>${esc(i18n('Voyage'))}</dt><dd>${esc(st.voyageNo || c.voyageNo || '—')}</dd>
          <dt>${esc(i18n('Data version'))}</dt><dd>${esc(st.dataVersion ?? 1)}</dd>
        </dl>
        <p class="cmp-note">${esc(i18n('Amount entered by the company for the time at berth.'))}</p>
      </section>
      <section class="cmp-card cmp-tank">
        <h4>${esc(i18n('Calculated · tank measurements'))}</h4>
        <div class="cmp-big">${mapsT(tank.used)} t</div>
        <table class="maps-tbl cmp-calc"><tbody>
          <tr><td>${esc(i18n('Tank measurement before arrival'))}</td><td>${mapsDT(tank.before.t)}</td><td>${esc(tank.before.reference || '')}</td><td class="n">${mapsT(tank.before.robTonnes)} t</td></tr>
          ${tank.bunkers.map(b => `<tr><td>+ ${esc(i18n('Bunker delivery'))}</td><td>${mapsDT(b.t)}</td><td>${esc(b.documentNo || '')}</td><td class="n">${mapsT(b.massTonnes)} t</td></tr>`).join('')}
          <tr><td>− ${esc(i18n('Tank measurement after departure'))}</td><td>${mapsDT(tank.after.t)}</td><td>${esc(tank.after.reference || '')}</td><td class="n">${mapsT(tank.after.robTonnes)} t</td></tr>
          <tr class="sum"><td>= ${esc(i18n('Consumed between the two measurements'))}</td><td colspan="2"></td><td class="n">${mapsT(tank.used)} t</td></tr>
        </tbody></table>
        <dl class="maps-kv"><dt>${esc(i18n('Covers (UTC)'))}</dt><dd><b>${mapsDT(tank.before.t)} – ${mapsDT(tank.after.t)}</b> · <span>${esc(mapsDuration(tank.after.t - tank.before.t))}</span></dd></dl>
      </section>
    </div>
    <section class="cmp-strip">
      <h4>${esc(i18n('Periods covered by the two records'))} <small>(UTC)</small></h4>
      <div class="cmp-rows">
        <div class="cmp-row"><label>${esc(i18n('Declared'))}</label><div class="cmp-track">${span(decl.from, decl.to, 'cmp-decl')}
          ${pin(decl.from, `${esc(i18n('Arrival'))} ${mapsHM(decl.from)}`, 'up')}${pin(decl.to, `${esc(i18n('Departure'))} ${mapsHM(decl.to)}`, 'up')}</div></div>
        <div class="cmp-row"><label>${esc(i18n('Tank calculation'))}</label><div class="cmp-track">${tankSegs}
          ${pin(tank.before.t, `ROB ${mapsT(tank.before.robTonnes)} t · ${mapsHM(tank.before.t)}`, 'down')}
          ${tank.bunkers.map(b => pin(b.t, `+${mapsT(b.massTonnes)} t · ${mapsHM(b.t)}`, 'down bunk')).join('')}
          ${pin(tank.after.t, `ROB ${mapsT(tank.after.robTonnes)} t · ${mapsHM(tank.after.t)}`, 'down')}</div></div>
        <div class="cmp-row cmp-axis"><label></label><div class="cmp-track">${ticks.map(t => `<span style="left:${pct(t)}">${mapsHM(new Date(t))}</span>`).join('')}</div></div>
      </div>
      <div class="cmp-legend"><span><i class="cmp-decl"></i>${esc(i18n('Declared period'))}</span><span><i class="cmp-in"></i>${esc(i18n('Tank period, also declared'))}</span>
        <span><i class="cmp-out"></i>${esc(i18n('Tank period outside the declared period'))}: <b>${esc(mapsDuration(extra))}</b></span></div>
    </section>
    <div class="cmp-foot">
      <div><small>${esc(i18n('Difference (tank − declared)'))}</small><b>${mapsT(tank.used - decl.fuel)} t</b></div>
      <p>${esc(i18n('Both records are shown as they are. The tank calculation covers a longer period than the declaration; this screen does not judge either value and does not change the declared amount.'))}</p>
    </div>`;
  box.hidden = false; body.hidden = true; el.classList.add('cmp-on');
  $('[data-cmpback]', box).onclick = () => { MAPS_STATE.cmp = false; mapsWriteHash(true); mapsShowCompare(null); };
}

// liman ziyaretinin liman kalışı kayıtları: aynı limanın, ziyaret aralığıyla örtüşen liman emisyonu kaydı
const mapsCallStays = c => c.stays.filter(st => {
  const sa = mapsStamp(st.arrivalDate, st.arrivalTime), sd = mapsStamp(st.departureDate, st.departureTime);
  return st.arrivalPort === c.code && (!c.dep || !sa || sa <= c.dep) && (!sd || sd >= c.arr);
});
// kayıtlara bağlı rapor bulguları (doğrulayıcının talebi); açık olanlar önde
const mapsFindingsOf = ids => ids.flatMap(id => MAPS_DATA?.findings?.get(String(id)) || [])
  .sort((a, b) => (a.finding.status === 'Open' ? 0 : 1) - (b.finding.status === 'Open' ? 0 : 1));
const mapsCallFindings = c => mapsFindingsOf([c.key, ...mapsCallStays(c).map(st => st.id)]);
// seferin ayakları ve sefer süresince başlayan liman kalışları; bunlara bağlı bulgular ve talebin ilgili olduğu limanlar
const mapsSeferStays = s => s.stays.filter(st => { const sa = mapsStamp(st.arrivalDate, st.arrivalTime); return sa && sa >= s.start && sa <= s.end; });
const mapsSeferFindings = s => mapsFindingsOf([...s.legs.map(l => l.v.id), ...mapsSeferStays(s).map(st => st.id)]);
function mapsSeferWarnPorts(s) {
  const open = new Set(mapsSeferFindings(s).filter(f => f.finding.status === 'Open').map(f => String(f.finding.voyageId)));
  return [...s.legs.filter(l => open.has(String(l.v.id))).map(l => l.v.arrivalPort),
    ...mapsSeferStays(s).filter(st => open.has(String(st.id))).map(st => st.arrivalPort)];
}
const mapsDate = d => d ? mapsDay(new Date(/T/.test(d) ? d : `${d}T00:00:00Z`)) : '';
// onay bekleyen sefer taslağı kutusu (sefer paneli ve liman ziyareti kartı)
const mapsDraftBox = d => d ? `<div class="maps-draft">
    <div class="vf-h"><b>${esc(i18n('Voyage draft'))} ${esc(d.voyageNo)}</b><span class="spill purple">${esc(i18n(d.ready ? 'Ready for approval' : 'Fields missing'))}</span></div>
    <p>${esc(i18n('This voyage has not been approved yet. It is shown from the draft and is not a recorded voyage.'))}</p>
    <button type="button" class="btn" data-draft="${esc(d.id)}">${esc(i18n('Open draft'))}</button></div>` : '';
const mapsBindDraft = panel => panel.querySelectorAll('[data-draft]').forEach(b => b.onclick = () => { location.hash = `#private/myfleet/drafts/${encodeURIComponent(b.dataset.draft)}`; });
function mapsFindingBox(list) {
  return list.map(({ reportId, regime, period, finding: f }) => {
    const open = f.status === 'Open', byVerifier = f.reportedByType === 'Dogrulayici';
    return `<div class="maps-vfind${open ? '' : ' closed'}">
      <div class="vf-h"><b>${esc(i18n(byVerifier ? 'Request from the verifier' : 'Report finding'))}</b>
        <span class="spill ${open ? 'amber' : 'green'}">${esc(i18n(open ? 'Open' : 'Closed'))}</span></div>
      <small class="vf-meta">${esc(f.reportedByOrg || f.reportedBy)} · ${mapsDate(f.reportedAt)} · ${regime === 'FuelEu' ? 'FuelEU' : 'MRV'} ${esc(period)} · ${esc(i18n('Finding'))} ${esc(f.number)}${f.voyage ? ` · ${esc(f.voyage)}` : ''}</small>
      <p class="vf-desc">${esc(f.description)}</p>
      ${f.requestedAction ? `<p class="vf-req"><b>${esc(i18n('Requested from the company'))}</b><span>${esc(f.requestedAction)}</span></p>` : ''}
      ${f.dueDate ? `<p class="vf-due"><b>${esc(i18n('Due date'))}:</b> <span>${mapsDate(f.dueDate)}</span></p>` : ''}
      <button type="button" class="btn" data-rep="${esc(reportId)}" data-reptab="findings">${esc(i18n('Open the finding in the report'))}</button></div>`;
  }).join('');
}

function renderPortCallPanel(all, pc) {
  const panel = $('#mapsPanel'); if (!panel) return;
  const periodText = MAPS_STATE.period.length === 4 ? MAPS_STATE.period : mapsMonthName(MAPS_STATE.period);
  const list = all.filter(c => !MAPS_STATE.port || c.code === MAPS_STATE.port);
  const where = MAPS_STATE.port ? `${mapsPortName(MAPS_STATE.port)} (${MAPS_STATE.port})` : i18n('All ports');
  // düzeltme istenmiş rapor: istek rapora bağlıdır, tek bir liman ziyaretine değil; gemi için bir satırlık uyarı gösterilir
  const corrRep = (ship, year) => [...(ship._ers || []).map(r => ['MRV', r]), ...(ship._feus || []).map(r => ['FuelEU', r])]
    .find(([, r]) => String(r.period) === year && r.status === 'DuzeltmeIstendi');
  const alertBox = (ship, [k, r], extra = '') => `<div class="maps-alert">
      <b>${esc(ship.name)} · ${esc(k)} ${esc(r.period)} ${esc(i18n('emission report'))}: ${esc(i18n('Correction requested'))}</b>
      <span>${esc(i18n('The correction request belongs to the report, not to a single port call.'))}</span>${extra}
      <button type="button" class="btn" data-rep="${esc(r.id)}">${esc(i18n('Open report'))}</button></div>`;
  const bindReps = () => panel.querySelectorAll('[data-rep]').forEach(b => b.onclick = () => { location.hash = erDetailPath(b.dataset.rep, b.dataset.reptab || undefined); });
  if (!pc) {
    const ships = [...new Set(list.map(c => c.ship))], ports = new Set(list.map(c => c.code));
    const alerts = ships.map(s => [s, corrRep(s, MAPS_STATE.period.slice(0, 4))]).filter(([, r]) => r);
    const status = c => (c.dep ? '' : c.last ? `<span class="spill blue">${esc(i18n('In port'))}</span>`
      : `<span class="spill amber">${esc(i18n('Departure not recorded'))}</span>`)
      + (mapsCallFindings(c).some(f => f.finding.status === 'Open') ? ` <span class="spill red">${esc(i18n('Verifier request'))}</span>` : '')
      + (c.draft ? ` <span class="spill purple">${esc(i18n('Draft'))}</span>` : '');
    panel.innerHTML = `<h3 class="maps-ph">${esc(where)} · ${esc(periodText)}</h3>
      <p class="maps-sub">${list.length} ${esc(i18n('port calls'))} · ${ships.length} ${esc(i18n('ships'))} · ${ports.size} ${esc(i18n('ports'))}</p>
      ${alerts.map(([s, a]) => alertBox(s, a)).join('')}
      ${list.length ? `<table class="maps-tbl"><thead><tr><th>${esc(i18n('Ship'))}</th><th>${esc(i18n('Voyage'))}</th><th>${esc(i18n('Port'))}</th><th>${esc(i18n('Came from'))}</th>
        <th>${esc(i18n('Arrival (UTC)'))}</th><th>${esc(i18n('Departure (UTC)'))}</th><th>${esc(i18n('Status'))}</th></tr></thead>
        <tbody>${list.map(c => `<tr data-pc="${esc(c.key)}"${c.key === MAPS_STATE.lastPc ? ' class="last"' : ''}><td>${esc(c.ship.name)}</td><td>${esc(c.voyageNo || '—')}</td>
          <td>${esc(mapsPortName(c.code))}</td><td>${esc(mapsPortName(c.from))}</td><td>${mapsDT(c.arr)}</td><td>${mapsDT(c.dep)}</td><td>${status(c)}</td></tr>`).join('')}</tbody></table>`
        : `<p class="maps-note">${esc(i18n('No port calls in this period.'))}</p>`}
      <p class="maps-tip2">${esc(i18n('Click a port on the map to filter the list; select a row to open the port call card.'))}</p>`;
    panel.querySelectorAll('[data-pc]').forEach(r => r.onclick = () => { MAPS_STATE.pc = r.dataset.pc; mapsWriteHash(true); drawFleetMap(); });
    bindReps();
    mapsShowCompare(null);
    return;
  }
  // liman ziyareti kartı: varış, kalkış, kalış süresi ve limanda tüketilen yakıt. Beyan: aynı limanın, ziyaret aralığıyla örtüşen liman
  // emisyonu kaydı. Tank hesabı: varıştan önceki son ölçüm + aradaki ikmaller − kalkıştan sonraki ilk ölçüm. İki değer yan yana
  // gösterilir; ekran hangisinin doğru olduğuna karar vermez ve beyanı değiştirmez
  const c = pc;
  const local = d => d && c.code.startsWith('TR') ? ` · ${i18n('local')} ${new Date(d.getTime() + 3 * 36e5).toISOString().slice(11, 16)} (TSİ)` : '';
  const stays = mapsCallStays(c);
  const callFindings = mapsCallFindings(c);
  const fuel = stays.flatMap(st => st.fuels || []).filter(f => f.mass != null).reduce((t, f) => t + +f.mass, 0);
  // taslaktan gelen rıhtım yakıtı: boşsa (Bilinmiyor) karşılaştırma yapılmaz
  const draftStay = stays.some(st => st.draft), unknown = stays.some(st => (st.fuels || []).some(f => f.mass == null));
  const covers = stays.map(st => `${mapsDT(mapsStamp(st.arrivalDate, st.arrivalTime))} – ${mapsDT(mapsStamp(st.departureDate, st.departureTime))}`).join('<br>');
  const rep = corrRep(c.ship, String(c.arr.getUTCFullYear()));
  const tank = mapsTankCalc(c);
  const decl = stays.length && !unknown ? { stays, fuel, from: new Date(Math.min(...stays.map(st => mapsStamp(st.arrivalDate, st.arrivalTime)))),
    to: new Date(Math.max(...stays.map(st => mapsStamp(st.departureDate, st.departureTime)))) } : null;
  const extra = tank && decl ? Math.max(0, decl.from - tank.before.t) + Math.max(0, tank.after.t - decl.to) : 0;
  // limana süzülmüşse aynı limanın diğer ziyaretleri kartın üstünde kısa liste olarak kalır (seçili satır vurgulu)
  const mini = MAPS_STATE.port && list.length > 1 ? `<table class="maps-tbl maps-mini"><thead><tr><th>${esc(i18n('Ship'))}</th><th>${esc(i18n('Voyage'))}</th>
      <th>${esc(i18n('Arrival (UTC)'))}</th><th>${esc(i18n('Departure (UTC)'))}</th></tr></thead>
      <tbody>${list.map(x => `<tr data-pc="${esc(x.key)}"${x.key === c.key ? ' class="on"' : ''}><td>${esc(x.ship.name)}</td><td>${esc(x.voyageNo || '—')}</td>
        <td>${mapsDT(x.arr)}</td><td>${mapsDT(x.dep)}</td></tr>`).join('')}</tbody></table>` : '';
  panel.innerHTML = `<button type="button" class="maps-back" data-list>‹ ${esc(where)} · ${esc(periodText)}: ${esc(i18n('Port calls'))} (${list.length})</button>
    ${mini}
    ${rep ? alertBox(c.ship, rep, '<span class="maps-alertnote" id="mapsAlertNote"></span>') : ''}
    <h3 class="maps-ph">${esc(c.ship.name)}${c.voyageNo ? ` · ${esc(c.voyageNo)}` : ''}</h3>
    <p class="maps-sub">${esc(i18n('Port call card'))} · IMO ${esc(c.ship._imo)} · ${esc(mapsPortName(c.code))} (${esc(c.code)})</p>
    ${mapsDraftBox(c.draft)}
    ${mapsFindingBox(callFindings)}
    <dl class="maps-kv">
      ${c.voyageNo ? `<dt>${esc(i18n('Voyage'))}</dt><dd>${esc(c.voyageNo)}</dd>` : ''}
      <dt>${esc(i18n('Came from'))}</dt><dd>${esc(mapsPortName(c.from))} (${esc(c.from)}) · ${esc(i18n('departure'))} ${mapsDT(c.fromDep)} UTC</dd>
      <dt>${esc(i18n('Arrival'))}</dt><dd><b>${mapsDT(c.arr)} UTC</b>${local(c.arr)}</dd>
      <dt>${esc(i18n('Departure'))}</dt><dd>${c.dep ? `<b>${mapsDT(c.dep)} UTC</b>${local(c.dep)}` : esc(i18n(c.last ? 'In port' : 'Departure not recorded'))}</dd>
      ${c.to ? `<dt>${esc(i18n('Next port'))}</dt><dd>${esc(mapsPortName(c.to))} (${esc(c.to)}) · ${esc(i18n('arrival'))} ${mapsDT(c.toArr)} UTC</dd>` : ''}
      <dt>${esc(i18n('Time in port'))}</dt><dd>${c.dep ? esc(mapsDuration(c.dep - c.arr)) : '—'}</dd>
    </dl>
    <h4 class="maps-h4">${esc(i18n('Fuel consumed in port'))}</h4>
    <table class="maps-tbl"><thead><tr><th>${esc(i18n('Source'))}</th><th>${esc(i18n('Covers (UTC)'))}</th><th>${esc(i18n('Amount'))}</th></tr></thead>
      <tbody><tr><td>${esc(i18n(draftStay ? 'Draft · fuel at berth' : 'Declared · port emissions record'))}</td><td>${stays.length ? covers : '—'}</td>
          <td><b>${!stays.length ? esc(i18n('No port emissions record')) : unknown ? esc(i18n('Unknown: complete the draft')) : `${mapsT(fuel)} t`}</b></td></tr>
        <tr><td>${esc(i18n('Calculated · tank measurements'))}</td><td>${tank ? `${mapsDT(tank.before.t)} – ${mapsDT(tank.after.t)}` : '—'}</td>
          <td>${tank ? `<b>${mapsT(tank.used)} t</b><small class="maps-formula">${mapsT(tank.before.robTonnes)}${tank.bunkers.map(b => ` + ${mapsT(b.massTonnes)}`).join('')} − ${mapsT(tank.after.robTonnes)}</small>`
            : esc(i18n('No tank measurement around this port call'))}</td></tr></tbody></table>
    ${tank && decl ? `<div class="maps-boxes maps-diff">
        <div><small>${esc(i18n('Difference (tank − declared)'))}</small><b>${mapsT(tank.used - decl.fuel)} t</b><em>${esc(i18n('Shown for review; the declaration is not changed'))}</em></div>
        <div><small>${esc(i18n('Covered only by the tank calculation'))}</small><b><span>${esc(mapsDuration(extra))}</span></b><em>${esc(i18n('The two records do not cover the same period'))}</em></div>
      </div>` : ''}
    <p class="maps-tip2">${esc(i18n(tank ? 'The tank calculation is the measurement before arrival, plus bunkers delivered in port, minus the measurement after departure.'
      : 'There is no tank measurement before arrival and after departure for this port call, so the declared amount cannot be compared here.'))}</p>
    <div class="maps-btns">${tank && decl ? `<button type="button" class="btn dark" data-cmp>${esc(i18n('Compare records'))}</button>` : ''}
      <button type="button" class="btn" data-port>${esc(i18n('Open port emissions'))}</button>
      <button type="button" class="btn" data-list>${esc(i18n('Back to list'))}</button></div>`;
  panel.querySelectorAll('[data-list]').forEach(b => b.onclick = () => { MAPS_STATE.lastPc = c.key; MAPS_STATE.pc = ''; MAPS_STATE.cmp = false; mapsWriteHash(true); drawFleetMap(); });
  panel.querySelectorAll('[data-pc]').forEach(r => r.onclick = () => { MAPS_STATE.pc = r.dataset.pc; MAPS_STATE.cmp = false; mapsWriteHash(true); drawFleetMap(); });
  $('[data-port]', panel).onclick = () => { MAPS_STATE.lastPc = c.key; location.hash = `#private/myfleet/ship/${encodeURIComponent(c.ship._imo)}/edit/port`; };
  const cmpBtn = $('[data-cmp]', panel);
  if (cmpBtn) cmpBtn.onclick = () => { MAPS_STATE.cmp = true; mapsWriteHash(true); mapsShowCompare({ c, decl, tank, extra }); };
  mapsShowCompare(MAPS_STATE.cmp && tank && decl ? { c, decl, tank, extra } : null);
  bindReps(); mapsBindDraft(panel);
  // düzeltme isteğinin kimden, ne zaman ve hangi notla geldiği (bildirim rapora bağlıdır)
  if (rep) api.emissionReport(rep[1].id).then(r => {
    const box = $('#mapsAlertNote'); if (!box || MAPS_STATE.pc !== c.key) return;
    const e = (r.events || []).filter(x => !x.rejected && ['DuzeltmeIste', 'KararOncesiDuzeltmeIste'].includes(x.trigger)).pop();
    if (e) box.textContent = `${e.actorOrgName || ''} · ${fmtDMY(e.at)}${e.note ? ` · ${e.note}` : ''}`;
  }).catch(() => {});
}

function renderMapsPanel(inP, sel) {
  const panel = $('#mapsPanel'); if (!panel) return;
  const data = MAPS_DATA, name = c => data.ports.get(c)?.name || c;
  const ship = SHIPS.find(s => s._imo === MAPS_STATE.imo);
  const periodText = MAPS_STATE.period.length === 4 ? MAPS_STATE.period : mapsMonthName(MAPS_STATE.period);
  const head = `${ship ? ship.name : i18n('All ships')} · ${periodText}`;
  const open = s => { MAPS_STATE.sefer = s ? s.id : ''; MAPS_STATE.call = null; const sel2 = $('#mapsSefer'); if (sel2) sel2.value = MAPS_STATE.sefer; drawFleetMap(); };
  if (!sel) {
    panel.innerHTML = `<h3 class="maps-ph">${esc(head)}: ${esc(i18n('voyages'))} (${inP.length})</h3>
      <div class="maps-list">${inP.map((s, i) => `<button type="button" class="maps-row${mapsSeferFindings(s).some(f => f.finding.status === 'Open') ? ' warn' : ''}" data-i="${i}"><b>${esc(mapsSeferLabel(s))}${mapsSeferFindings(s).some(f => f.finding.status === 'Open') ? ` <span class="spill red">${esc(i18n('Verifier request'))}</span>` : ''}${s.draft ? ` <span class="spill purple">${esc(i18n('Draft'))}</span>` : ''}</b>
        <span>${esc(s.ship.name)} · ${mapsDay(s.start)} – ${mapsDay(s.end)} · ${s.calls.length} ${esc(i18n('ports'))}</span></button>`).join('') || `<p class="maps-note">${esc(i18n('No voyages in this period.'))}</p>`}</div>`;
    panel.querySelectorAll('[data-i]').forEach(b => b.onclick = () => open(inP[+b.dataset.i]));
    return;
  }
  const year = String(sel.start.getUTCFullYear());
  const rep = (sel.ship._ers || []).find(r => String(r.period) === year) || (sel.ship._feus || []).find(r => String(r.period) === year);
  const back = `<button type="button" class="maps-back" data-back>‹ ${esc(head)}: ${esc(i18n('voyages'))} (${inP.length})</button>`;
  const roleCell = c => esc(i18n(MAPS_ROLE[c.role]));
  if (MAPS_STATE.call != null && sel.calls[MAPS_STATE.call]) {
    const i = MAPS_STATE.call, c = sel.calls[i], prev = sel.calls[i - 1], next = sel.calls[i + 1];
    const local = d => d && c.code.startsWith('TR') ? ` · ${i18n('local')} ${new Date(d.getTime() + 3 * 36e5).toISOString().slice(11, 16)} (TSİ)` : '';
    // limanda tüketilen yakıt: aynı limanın, uğrak aralığıyla örtüşen liman emisyonu kaydından
    const stays = sel.stays.filter(st => st.arrivalPort === c.code && (!c.dep || mapsStamp(st.arrivalDate, st.arrivalTime) <= c.dep)
      && (!c.arr || mapsStamp(st.departureDate, st.departureTime) >= c.arr));
    const fuel = stays.flatMap(st => st.fuels || []).filter(f => f.mass != null).reduce((t, f) => t + +f.mass, 0);
    panel.innerHTML = `<button type="button" class="maps-back" data-sefer>‹ ${esc(mapsSeferLabel(sel))}</button>
      <h3 class="maps-ph">${esc(name(c.code))} (${esc(c.code)}) · ${esc(i18n(MAPS_ROLE[c.role]))}
        ${rep ? `<span class="maps-badge">${esc(erDetailStatus(rep.status))}</span>` : ''}</h3>
      <p class="maps-sub">${esc(sel.ship.name)} · ${esc(i18n('visit'))} ${i + 1} / ${sel.calls.length}</p>
      <dl class="maps-kv">
        ${prev ? `<dt>${esc(i18n('Came from'))}</dt><dd>${esc(name(prev.code))} (${esc(prev.code)}) · ${esc(i18n('departure'))} ${mapsDT(prev.dep)} UTC</dd>` : ''}
        <dt>${esc(i18n('Arrival'))}</dt><dd>${c.arr ? `<b>${mapsDT(c.arr)} UTC</b>${local(c.arr)}` : '—'}</dd>
        <dt>${esc(i18n('Departure'))}</dt><dd>${c.dep ? `<b>${mapsDT(c.dep)} UTC</b>${local(c.dep)}` : '—'}</dd>
        ${next ? `<dt>${esc(i18n('Next port'))}</dt><dd>${esc(name(next.code))} (${esc(next.code)}) · ${esc(i18n('arrival'))} ${mapsDT(next.arr)} UTC</dd>` : ''}
      </dl>
      <div class="maps-boxes">
        <div><small>${esc(i18n('Time in port'))}</small><b>${c.arr && c.dep ? esc(mapsDuration(c.dep - c.arr)) : '—'}</b><em>${esc(i18n('Arrival → departure'))}</em></div>
        <div><small>${esc(i18n('Fuel consumed in port'))}</small><b>${stays.length ? `${num(fuel, 1)} t` : '—'}</b><em>${esc(i18n(stays.length ? 'From the port emissions record' : 'No port emissions record'))}</em></div>
      </div>
      <div class="maps-btns"><button type="button" class="btn" data-sefer>${esc(i18n('Back to voyage'))}</button>
        <button type="button" class="btn" data-port>${esc(i18n('Port emissions'))}</button></div>`;
    panel.querySelectorAll('[data-sefer]').forEach(b => b.onclick = () => { MAPS_STATE.call = null; drawFleetMap(); });
    $('[data-port]', panel).onclick = () => { location.hash = `#private/myfleet/ship/${encodeURIComponent(sel.ship._imo)}/edit/port`; };
    return;
  }
  const rows = sel.calls.map((c, i) => ({ c, i })).filter(({ c }) => !MAPS_STATE.onlyCalls || c.role === 'call');
  panel.innerHTML = `${back}
    <h3 class="maps-ph">${esc(mapsSeferLabel(sel))}</h3>
    <p class="maps-sub">${esc(sel.ship.name)} · IMO ${esc(sel.ship._imo)} · ${mapsDay(sel.start)} – ${mapsDay(sel.end)} · ${sel.calls.length} ${esc(i18n('ports'))}</p>
    <div class="maps-box"><div class="maps-boxh">${esc(i18n('Related report'))}${rep ? `<span class="maps-badge">${esc(erDetailStatus(rep.status))}</span>` : ''}</div>
      <div class="maps-boxb">${rep ? `${esc(rep.regime === 'FuelEu' || (sel.ship._feus || []).includes(rep) ? 'FuelEU' : 'MRV')} ${esc(rep.period)} ${esc(i18n('emission report'))}
        <button type="button" class="btn" data-rep>${esc(i18n('Open report'))}</button>` : esc(i18n('No report for this period yet.'))}</div>
      <div class="maps-notes" id="mapsNotes"></div></div>
    ${mapsDraftBox(sel.draft)}
    ${mapsFindingBox(mapsSeferFindings(sel))}
    <h4 class="maps-h4">${esc(i18n(MAPS_STATE.onlyCalls ? 'Intermediate calls' : 'Visit order'))}</h4>
    <table class="maps-tbl"><thead><tr><th>${esc(i18n('Seq.'))}</th><th>${esc(i18n('Role'))}</th><th>${esc(i18n('Port'))}</th>
      <th>${esc(i18n('Arrival (UTC)'))}</th><th>${esc(i18n('Departure (UTC)'))}</th><th>${esc(i18n('Time in port'))}</th></tr></thead>
      <tbody>${rows.map(({ c, i }) => `<tr data-call="${i}"><td>${i + 1}</td><td>${roleCell(c)}</td><td>${esc(name(c.code))} (${esc(c.code)})</td>
        <td>${mapsDT(c.arr)}</td><td>${mapsDT(c.dep)}</td><td>${c.arr && c.dep ? esc(mapsDuration(c.dep - c.arr)) : '—'}</td></tr>`).join('')
        || `<tr><td colspan="6">${esc(i18n('This voyage has no intermediate port calls.'))}</td></tr>`}</tbody></table>
    <p class="maps-tip2">${esc(i18n('Click a port on the map or in the list to open its port call card.'))}</p>`;
  $('[data-back]', panel).onclick = () => open(null);
  panel.querySelectorAll('.maps-vfind [data-rep]').forEach(b => b.onclick = () => { location.hash = erDetailPath(b.dataset.rep, 'findings'); });
  mapsBindDraft(panel);
  panel.querySelectorAll('[data-call]').forEach(r => r.onclick = () => { MAPS_STATE.call = +r.dataset.call; drawFleetMap(); });
  if (rep) {
    $('[data-rep]', panel).onclick = () => { location.hash = erDetailPath(rep.id); };
    // raporun bildirimleri (ek bilgi talebi, düzeltme isteği): bildirimler sefere değil rapora bağlıdır
    api.emissionReport(rep.id).then(r => {
      const box = $('#mapsNotes'); if (!box || MAPS_STATE.sefer !== sel.id) return;
      const ev = (r.events || []).filter(e => !e.rejected && ['EkBilgiIste', 'DuzeltmeIste', 'KararOncesiDuzeltmeIste'].includes(e.trigger)).slice(-2).reverse();
      box.innerHTML = ev.map(e => `<div class="maps-note2"><b>${esc(i18n(e.trigger === 'EkBilgiIste' ? 'Request for additional information' : 'Correction requested'))}</b>
        <span>${esc(e.actorOrgName || '')} · ${esc(fmtDMY(e.at))}${e.note ? ` · ${esc(e.note)}` : ''}</span></div>`).join('');
    }).catch(() => {});
  }
}

// ---- Sefer taslakları: şirketin kendi sisteminden gelen sefer verisi, her alan kaynağı ve durumuyla. Bilinmeyen alan dosyadan
// tamamlanır; taslağı tamamlayan kişi onaylayamaz, şirketin onaylayıcısı onaylar. Onayda sefer ve liman kalışı kayıtları oluşur ----
const VD_FIELD = {
  departurePort: 'Departure port', departureAt: 'Departure (UTC)', arrivalPort: 'Arrival port', arrivalAt: 'Arrival (UTC)',
  portDepartureAt: 'Departure from port (UTC)', distanceNm: 'Distance', seaFuel: 'Fuel at sea (HFO)', berthFuel: 'Fuel at berth (MGO)',
};
const vdValue = (d, f) => {
  if (f.value == null) return '—';
  if (/Port$/.test(f.key)) return `${esc(d.portNames[f.value] || f.value)} (${esc(f.value)})`;
  if (/At$/.test(f.key)) { const m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}:\d{2})/.exec(f.value); return m ? `${m[3]}.${m[2]}.${m[1]} ${m[4]}` : esc(f.value); }
  if (f.key === 'distanceNm') return `${Number(f.value).toLocaleString(mapsLocale())} nm`;
  return `${mapsT(f.value)} t`;
};
const vdSource = (d, f) => f.source === 'file'
  ? `<b>${esc(i18n('Shift file'))}</b><small>${esc((f.sourceDetail || '').split(' · ')[0])} · ${esc(i18n('rows'))} ${esc((f.sourceDetail || '').split(' · ')[1] || '')}</small>`
  : `<b>${esc(i18n(d.connection))}</b>${d.simulated ? ` <span class="spill gray">${esc(i18n('Simulated'))}</span>` : ''}`;
const VD_STATUS = { auto: ['green', 'Automatically accepted'], unknown: ['red', 'Unknown'], file: ['teal', 'Completed from file'] };
const vdWhen = iso => iso ? `${mapsDay(new Date(iso))} ${mapsHM(new Date(iso))} UTC` : '';

async function renderVoyageDrafts(id) {
  // oturum bilgisi henüz yüklenmemişse (doğrudan bağlantı) beklenmez; şirket dışı kullanıcıya API zaten 403 döner
  if (CURRENT_ME && CURRENT_ME.workspace !== 'Sirket') { location.replace('#private/myfleet'); return; }
  $('#view').innerHTML = messageBoardHtml('myfleet') + `<section class="detail cfg vd-page"><p role="status">${esc(i18n('Loading…'))}</p></section>`;
  bindMessageBoard('myfleet');
  const page = $('.vd-page');
  let d;
  try {
    if (!id) {
      const r = await api.voyageDrafts();
      page.innerHTML = `<button type="button" class="maps-back" data-fleet>‹ ${esc(i18n('My Fleet'))}</button>
        <h2 class="pub-title">${esc(i18n('Voyage drafts'))}</h2>
        <table class="grid cfg-grid vd-list"><thead><tr><th>${esc(i18n('Voyage'))}</th><th>${esc(i18n('Ship'))}</th><th>${esc(i18n('Received'))}</th>
          <th>${esc(i18n('Source'))}</th><th>${esc(i18n('Status'))}</th></tr></thead>
          <tbody>${r.drafts.map(x => `<tr data-vd="${esc(x.id)}"><td><b>${esc(x.voyageNo)}</b></td><td>${esc(x.shipName)} · IMO ${esc(x.imo)}</td>
            <td>${vdWhen(x.receivedAt)}</td><td>${esc(i18n(x.connection))}${x.simulated ? ` <span class="spill gray">${esc(i18n('Simulated'))}</span>` : ''}</td>
            <td>${x.status === 'Onaylandi' ? `<span class="spill green">${esc(i18n('Approved'))}</span>`
              : x.ready ? `<span class="spill blue">${esc(i18n('Ready for approval'))}</span>` : `<span class="spill red">${esc(i18n('Fields missing'))}</span>`}</td></tr>`).join('')
            || `<tr><td colspan="5">${esc(i18n('There are no voyage drafts.'))}</td></tr>`}</tbody></table>`;
      $('[data-fleet]', page).onclick = () => { location.hash = '#private/myfleet'; };
      page.querySelectorAll('[data-vd]').forEach(tr => tr.onclick = () => { location.hash = `#private/myfleet/drafts/${tr.dataset.vd}`; });
      return;
    }
    d = await api.voyageDraft(id);
  } catch (e) { page.innerHTML = `<p class="maps-note maps-error">${esc((e && e.message) || 'The voyage draft could not be loaded.')}</p>`; return; }
  const draw = () => {
    const approved = d.status === 'Onaylandi';
    const missing = d.fields.filter(f => f.value == null).length;
    page.innerHTML = `<button type="button" class="maps-back" data-vdlist>‹ ${esc(i18n('Voyage drafts'))}</button>
      <div class="vd-head">
        <h2 class="pub-title">${esc(i18n('Voyage draft'))} ${esc(d.voyageNo)} · ${esc(d.shipName)} <small>IMO ${esc(d.imo)}</small></h2>
        ${approved ? `<span class="spill green">${esc(i18n('Approved'))}</span>` : `<span class="spill amber">${esc(i18n('Draft'))}</span>`}
      </div>
      <p class="vd-sub">${esc(i18n('Received from'))}: <b>${esc(i18n(d.connection))}</b>${d.simulated ? ` <span class="spill gray">${esc(i18n('Simulated'))}</span>` : ''} · ${vdWhen(d.receivedAt)}
        ${d.preparedBy ? ` · ${esc(i18n('Completed by'))}: <b>${esc(d.preparedBy)}</b>` : ''}</p>
      ${preparerBand()}
      <table class="grid cfg-grid vd-fields"><thead><tr><th>${esc(i18n('Field'))}</th><th>${esc(i18n('Value'))}</th><th>${esc(i18n('Source'))}</th>
        <th>${esc(i18n('Status'))}</th><th></th></tr></thead>
        <tbody>${d.fields.map(f => { const [cls, lbl] = VD_STATUS[f.status] || ['gray', f.status]; return `<tr class="vd-${esc(f.status)}">
          <td>${esc(i18n(VD_FIELD[f.key] || f.key))}</td><td class="vd-val">${vdValue(d, f)}</td><td class="vd-src">${vdSource(d, f)}</td>
          <td><span class="spill ${cls}">${esc(i18n(lbl))}</span></td>
          <td>${!approved && f.value == null && /Fuel$/.test(f.key) ? `<button type="button" class="btn dark" data-file="${esc(f.key)}">${esc(i18n('Complete from file'))}</button>` : ''}</td></tr>`; }).join('')}</tbody></table>
      ${!approved && missing ? `<p class="vd-hint">${esc(i18n('Fields marked Unknown were not sent by the company system. Complete them from the shift (consumption) file; the rows used are recorded as the source.'))}
        <a href="/demo/vardiya_V024.csv" download>${esc(i18n('Sample shift file'))}</a></p>` : ''}
      <input type="file" id="vdFile" accept=".csv,.txt" hidden>
      <div class="vd-approve">
        ${approved ? `<p><b>${esc(i18n('Approved by'))}:</b> ${esc(d.approvedBy || '')} · ${vdWhen(d.approvedAt)}</p>
            <p>${esc(i18n('The voyage and the port stay at the arrival port were recorded and calculated.'))}</p>
            <div class="maps-btns"><button type="button" class="btn dark" data-vdmap>${esc(i18n('Show on map'))}</button></div>`
          : `<div class="maps-btns"><button type="button" class="btn dark" id="vdApprove"${d.approveBlock ? ' disabled' : ''}>${esc(i18n('Approve voyage'))}</button>
              <button type="button" class="btn" data-vdmap>${esc(i18n('Show on map'))}</button></div>
            <p class="vd-maphint">${esc(i18n('On the map the draft is drawn dashed; its port call card compares the fuel at berth with the tank measurements before you approve.'))}</p>
            ${d.approveBlock ? `<p class="vd-block">${esc(i18n(d.approveBlock))}</p>` : ''}
            <p class="vd-rule">${esc(i18n('The person who completes a draft cannot approve it; an approver of the company approves the voyage.'))}</p>`}
      </div>`;
    $('[data-vdlist]', page).onclick = () => { location.hash = '#private/myfleet/drafts'; };
    let key = '';
    const input = $('#vdFile', page);
    page.querySelectorAll('[data-file]').forEach(b => b.onclick = () => { key = b.dataset.file; input.value = ''; input.click(); });
    input.onchange = async () => {
      const file = input.files?.[0]; if (!file || !key) return;
      try { d = await api.completeDraftFieldFromFile(d.id, key, file.name, await file.text()); MAPS_DATA = null; toast(i18n('The field was completed from the file.')); draw(); }
      catch (e) { toast((e && e.message) || 'The file could not be read.'); }
    };
    const approve = $('#vdApprove', page);
    if (approve) approve.onclick = async () => {
      approve.disabled = true;
      try { d = await api.approveVoyageDraft(d.id); MAPS_DATA = null; toast(i18n('The voyage was approved.')); draw(); }
      catch (e) { approve.disabled = false; toast((e && e.message) || 'The voyage could not be approved.'); }
    };
    const toMap = $('[data-vdmap]', page);
    if (toMap) toMap.onclick = () => {
      const period = (d.fields.find(f => f.key === 'arrivalAt')?.value || '').slice(0, 7);
      const port = d.fields.find(f => f.key === 'arrivalPort')?.value || '';
      MAPS_DATA = null;
      // taslak: doğrudan taslağın liman ziyareti kartı; onaylı: o limanın ziyaret listesi
      location.hash = approved ? `#private/myfleet?view=map&tab=calls&period=${period}&imo=all&port=${port}`
        : `#private/myfleet?view=map&tab=calls&period=${period}&imo=${encodeURIComponent(d.imo)}&port=${port}&call=${encodeURIComponent(`draft:${d.id}`)}`;
    };
  };
  draw();
}
// Filom listesinin üstünde: tamamlanmayı ya da onayı bekleyen sefer taslağı bandı
function vdFleetBand() {
  const onList = () => CURRENT_ME?.workspace === 'Sirket' && location.hash === '#private/myfleet' && MAPS_VIEW !== 'map';
  if (!onList()) return;
  api.voyageDrafts().then(r => {
    const open = r.drafts.filter(x => x.status === 'Taslak');
    if (!open.length || $('#vdBand') || !onList()) return;
    // Filom ızgarasında mesaj panosunun altında tam genişlik bir satır; şirket uyarı bantları da aynı satıra alınır (üst üste)
    const view = $('#view'), mb = $('#view > .mb');
    if (!mb) return;
    mb.insertAdjacentHTML('afterend', '<div id="vdBandRow"></div>');
    const row = $('#vdBandRow');
    view.querySelectorAll(':scope > .cfg-band, :scope > #cfgPartnerBand').forEach(x => row.appendChild(x));
    row.insertAdjacentHTML('afterbegin', `<div class="cfg-band info vd-band" id="vdBand"><b>ℹ</b><span>${esc(i18n('Voyage drafts awaiting completion or approval'))}:</span>
      <b>${open.length}</b><span>${open.map(x => `${esc(x.voyageNo)} · ${esc(x.shipName)}`).join(', ')}</span>
      <button type="button" class="btn" data-vdopen>${esc(i18n('Open voyage drafts'))}</button></div>`);
    $('[data-vdopen]').onclick = () => { location.hash = '#private/myfleet/drafts'; };
  }).catch(() => {});
}

const ROLE_RENDER = { ruleprofiles: renderRuleProfiles, accreditations: renderAdminAccreditations, flagstates: renderAdminFlagStates, users: renderAdminUsers, announcements: renderAdminAnnouncements, support: renderSupport, config: renderConfig, verification: () => (CURRENT_ME ? renderEmissionReports() : renderVerification()), flagfleet: renderFlagFleet, oversight: renderOversight, quality: renderQuality, mplans: renderMonitoringPlans, ereports: renderEmissionReports };
function route() {
  closeMenu();
  tip.classList.remove('show');
  document.querySelectorAll('header.top').forEach(h => h.classList.remove('navopen'));
  // adresin "?" sonrası (harita süzgeçleri) bölüm adına karışmaz; sorgu MAP_QUERY'den okunur
  const [hashPath, hashQuery = ''] = location.hash.replace(/^#/, '').split('?');
  MAP_QUERY = new URLSearchParams(hashQuery);
  const parts = (hashPath || ROLES[state.role].home.replace(/^#/, '')).split('/');
  // FİLOM haritasının süzgeçleri adreste (geri tuşu, yenileme): görünüm, sekme, dönem, gemi, liman, liman ziyareti
  if (parts[1] === 'myfleet' && !parts[2]) mapsReadHash();
  // harita nesnesi React bileşeni değil: FİLOM listesinden çıkınca elle kaldırılır
  if (parts[1] !== 'myfleet' || parts[2]) closeMaps();
  // Oturum denetimi (H72, H78): oturum yoksa özel ekranlar hiç çizilmez, giriş ekranına gidilir
  if (parts[0] !== 'public' && !CURRENT_ME) { location.replace('#public/login'); return; }
  // şirketin FİLOM sayfası (liste ya da harita): yeni görünümün sayfa kapsamı (filom.css)
  document.body.classList.toggle('fl-filom', parts[0] !== 'public' && parts[1] === 'myfleet' && !parts[2] && CURRENT_ME?.workspace === 'Sirket');
  // H77: sunucuya istek atmayan ekranlarda da oturum düşmüşse giriş ekranına dönülür
  if (parts[0] !== 'public') fetch('/api/auth/me', { credentials: 'include' })
    .then(r => { if (r.status === 401) window.dispatchEvent(new Event('mrv:unauthorized')); }).catch(() => {});
  document.body.classList.toggle('public', parts[0] === 'public');
  if (parts[0] === 'public') return renderPublic(parts[1] || 'eumrv', parts[2], parts[3]);
  renderNav();
  const section = parts[1] || ROLES[state.role].home.split('/')[1];
  // H73: rolün menüsünde olmayan ekran adres çubuğundan açılmaz (rapor / plan listeleri yalnız akışın kullandığı rollerde)
  // E3 / H29: prototipten kalan Türkçe plan / rapor listeleri kullanılmaz (idare için Oversight); yalnız rapor ayrıntısı (#private/ereports/{id}) açılır
  // idare, Oversight'tan açtığı planın ayrıntısını görür (yalnız plan sayfası; şirketin filo ekranları değil)
  const mpView = parts[1] === 'myfleet' && parts[2] === 'ship' && /^(mrv|feu)-mp$/.test(parts[4] || '');
  const ROUTE_EXTRA = parts[2] ? { company: ['ereports'], verifier: ['ereports'], flagstate: ['ereports'], authority: ['ereports', ...(mpView ? ['myfleet'] : [])] } : {};
  if (![...ROLES[state.role].nav, ...(ROUTE_EXTRA[state.role] || [])].includes(section)) {
    location.replace(ROLES[state.role].home);
    return;
  }
  document.querySelectorAll('#privNav a').forEach(a => a.classList.toggle('active', a.dataset.nav === section));

  if (section === 'mycompanies' && parts[2] === 'company') renderCompany(parts[3], parts[4]);
  else if (section === 'myfleet' && parts[2] === 'drafts') renderVoyageDrafts(parts[3]);
  else if (section === 'myfleet' && parts[2] === 'ship' && parts[4] === 'edit') renderShipEdit(parts[3], parts[5]);
  else if (section === 'myfleet' && parts[2] === 'ship' && parts[4] === 'monitoring-plan') renderMonitoringPlan(parts[3], parts[5], parts[6]);
  else if (section === 'myfleet' && parts[2] === 'ship' && (parts[4] === 'mrv-mp' || parts[4] === 'feu-mp')) renderRealMonitoringPlan(decodeURIComponent(parts[3]), parts[5], parts[6]);
  else if (section === 'ereports' && parts[2]) renderEmissionReportDetail(parts[2], parts[3]);
  else if (section === 'ruleprofiles' && parts[2]) renderRuleProfile(parts[2]);
  else if (section === 'verifier') renderVerifier(parts[2]);
  else if (section === 'myfleet' && state.role === 'flagstate') renderListPage('flagfleet');
  else if (ROLE_RENDER[section]) ROLE_RENDER[section]();
  else if (LIST_PAGES[section]) {
    renderListPage(section);
    if (section === 'myfleet') vdFleetBand();
    // My Fleet'e her dönüşte gerçek ER durumlarını tazele (Submit sonrası güncel görünsün)
    if (section === 'myfleet' && ['Sirket', 'Dogrulayici'].includes(CURRENT_ME?.workspace))
      applyReportStatuses().then(changed => { if (changed && location.hash === '#private/myfleet') renderListPage('myfleet'); });
  }
  else {
    $('#view').innerHTML = messageBoardHtml(section) + `<div class="placeholder">${esc(section.toUpperCase())} — this section is not implemented yet.</div>`;
    bindMessageBoard(section);
  }
}
window.addEventListener('hashchange', () => {
  // H76: Geri tuşu / gezinme açık pencereyi de kapatır (alttaki sayfa değişirken pencere ekranda takılı kalmaz)
  openModals.slice().reverse().forEach(m => m.close());
  state.editingVerifier = false; state.mpEdit = null; state.mpSub = null; route();
});

document.querySelectorAll('.navtoggle').forEach(b => b.onclick = e => {
  e.stopPropagation();
  b.closest('header').classList.toggle('navopen');
});
// ===================== GERÇEK kimlik + veri (MRV-TR backend) =====================
// Sahte rol anahtarı yerine gerçek giriş: kim olduğun (çalışma alanın) rolü belirler.
const WS_ROLE = { Sirket: 'company', Dogrulayici: 'verifier', YetkiliIdare: 'authority', SistemYonetimi: 'sysadmin' };
const WS_LABEL = { Sirket: 'Company', Dogrulayici: 'Verifier', YetkiliIdare: 'Administering Authority', SistemYonetimi: 'System admin' };
let CURRENT_ME = null;

function applyUser(me) {
  // THETIS Flag State: kayıtla gelen (ülkesi belli) bayrak devleti hesabı; ülkesiz yetkili idare hesabı ayrı
  // bayrak devleti kurumun ülkesine göre (sunucudaki flagState); idarenin oluşturduğu kullanıcının profil ülkesi değil (H35)
  const role = me.workspace === 'YetkiliIdare' && me.flagState ? 'flagstate' : WS_ROLE[me.workspace] || 'company';
  state.role = role;
  document.body.dataset.role = role;   // rehber (guide.ts) role göre görev listeler
  // örnek verideki demo hesaplarının adı bir rol adıdır ("Şirket Yöneticisi"): İngilizce arayüzde "Welcome Şirket Yöneticisi" yerine
  // İngilizcesi yazılır, Türkçe arayüzde sözlük Türkçesine çevirir. Gerçek kullanıcıların adı olduğu gibi kalır
  ROLES[role].who = DEMO_NAMES[me.fullName] || me.fullName || me.userName;   // THETIS: "Welcome <kullanıcı adı soyadı>"
  // THETIS: "Verifier, Self register" / "Verifier, Created" (kayıt olan / Add User ile oluşturulan kullanıcı)
  const entity = role === 'flagstate' ? 'Flag' : { Sirket: 'Company', Dogrulayici: 'Verifier', YetkiliIdare: 'Administering Authority', SistemYonetimi: 'System admin' }[me.workspace];
  // THETIS güncel (7.0.1 / 10.2.2): "Company, Config Administrator" · "Verifier, Config Administrator"; bayrak devleti "Flag, Self register"
  ROLES[role].sub = role === 'sysadmin' ? 'System admin'
    : entity ? `${entity}, ${me.createdUser ? 'Created' : me.orgRole === 'KurumYoneticisi' && role !== 'flagstate' ? 'Config Administrator' : 'Self register'}` : (WS_LABEL[me.workspace] || '');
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
    _scopes: s.scopes || ['MrvEts', 'FuelEu'], _scopeCompanies: s.scopeCompanies || [],
    _particulars: (() => { try { return s.particulars ? JSON.parse(s.particulars) : null; } catch (e) { return null; } })(),
    inFleet: true, gt: null, mp: '', er: '', report: '', vr: '',
    feuRp: '', feuVr: '', feuMp: '', doc: '', scope: '', mpStatus: '', erStatus: '', docDate: '',
    alert: shipMissingParticulars({ name: s.name, type: s.shipType, flag: s.flag }).length
      ? shipAlertText({ name: s.name, imo: s.imo }) : '',
  };
}
// Gemileri GERÇEK backend'den yükle (sunucu role/kuruma göre süzer):
//  Şirket → /api/fleet (kendi filosu + atamalar) · Doğrulayıcı → /api/ships (atandığı gemiler)
//  Yetkili idare → /api/ships (yalnız kendisine sunulmuş rapor ya da plan olan gemiler; bayrak devleti: bayrağındaki gemiler)
async function loadRealShips(me) {
  try {
    let list;
    if (me.workspace === 'Sirket') {
      const r = await api.fleet();
      list = r.ships.map((s, i) => mapRealShip(s, i, me, s.assignments, me.organizationName));
      FORMER_SHIPS = (r.formerShips || []).map((s, i) => ({ ...mapRealShip(s, 1000 + i, me, [], me.organizationName), inFleet: false }));
    } else if (me.workspace === 'Dogrulayici') {
      // THETIS: doğrulayıcı filosunu şirketler kurar — yalnız atandığı gemiler (kapsam + şirket)
      const r = await api.ships();
      // hesabın hangi doğrulayıcı kurumu atandıysa Verifier sütununda o görünür
      list = r.ships.map((s, i) => mapRealShip(s, i, me, (s.assignments || []).map(a => ({ regime: a.regime === 'FuelEu' ? 'FuelEu' : 'Mrv', verifierName: a.verifierName })), ''));
      FORMER_SHIPS = [];
    } else {
      const r = await api.ships();
      list = r.ships.map((s, i) => ({ ...mapRealShip(s, i, me, [], s.company || ''),
        verifier: s.verifier || '', erStatus: s.erStatus || '', period: s.period ? String(s.period) : '', _flagReportId: s.reportId || null }));
    }
    SHIPS.length = 0;
    list.forEach(x => SHIPS.push(x));
    if (me.workspace === 'Sirket' || me.workspace === 'Dogrulayici') await applyReportStatuses();
    SHIPS_FROM_SERVER = true;
    dataWarning('ships', null);
  } catch (e) {
    // gerçek oturumda prototip gemiler gösterilmez: sunucudan hiç yüklenemediyse liste boş kalır; daha önce yüklenmişse son
    // gerçek veri kalır. Her iki durumda neden yüklenemediği her ekranda söylenir
    if (!SHIPS_FROM_SERVER) { SHIPS.length = 0; FORMER_SHIPS = []; }
    dataWarning('ships', `The fleet could not be loaded: ${(e && e.message) || e}`);
  }
}
let SHIPS_FROM_SERVER = false;   // SHIPS bu oturumda sunucudan en az bir kez yüklendi mi (yüklenmediyse prototip değil boş)

// Veri uyarısı bandı: sunucuya ulaşılamıyor ya da bir liste yüklenemedi — ekran sessizce eski / prototip veriyle devam etmez.
// "Try again" verileri sunucudan yeniden yükler; sunucu yanıt verince ulaşılamama uyarısı kendiliğinden kalkar.
const DATA_WARNINGS = new Map();
function dataWarning(key, message) {
  if (message) DATA_WARNINGS.set(key, message); else DATA_WARNINGS.delete(key);
  let band = document.getElementById('dataWarnBand');
  if (!DATA_WARNINGS.size) { band?.remove(); return; }
  if (!band) {
    band = document.createElement('div');
    band.id = 'dataWarnBand';
    band.className = 'data-warn-band';
    band.setAttribute('role', 'alert');
    document.body.prepend(band);
  }
  const texts = DATA_WARNINGS.has('offline') ? [DATA_WARNINGS.get('offline')] : [...DATA_WARNINGS.values()];
  band.innerHTML = `<b>⚠ Warning!</b> <span>${texts.map(esc).join(' ')}</span> <button type="button" class="btn" data-warn-retry>Try again</button>`;
  $('[data-warn-retry]', band).onclick = async () => {
    const button = $('[data-warn-retry]', band);
    button.disabled = true;
    try { if (CURRENT_ME) { await loadCfgCompanies(); await loadRealShips(CURRENT_ME); } route(); }
    finally { if (button.isConnected) button.disabled = false; }
  };
}
window.addEventListener('mrv:offline', () => dataWarning('offline', OFFLINE_MESSAGE));
window.addEventListener('mrv:online', () => dataWarning('offline', null));

// Filodan çıkarılmış gemiler: işlenmiş veriler "In Fleet = No" filtresiyle görüntülenir (THETIS)
let FORMER_SHIPS = [];
// THETIS My Fleet: gemilerin ve emisyon raporlarının birleşimi — her gemi için raporsuz bir satır + her MRV ER için bir satır
const erDM = d => d ? `${String(d).slice(8, 10)}/${String(d).slice(5, 7)}` : '';
function fleetRows() {
  const out = [];
  for (const s of [...SHIPS, ...FORMER_SHIPS]) {
    if (!s._imo || !s._ers) { out.push(s); continue; }
    out.push({ ...s, report: '', period: '', periodNote: '', er: '', erStatus: '', _er: null, _feu: null });
    for (const r of s._ers) {
      const st = erDetailStatus(r.status);
      // kısmi rapor: "2024 (from 01/01 to 15/05)"
      const periodNote = r.partialFrom ? `from ${erDM(r.partialFrom)} to ${erDM(r.partialTo)}` : '';
      out.push({ ...s, report: `MRV: ${st}`, period: r.period, periodNote, er: st, erStatus: st, _er: r,
        vr: r.vrStatus ? `MRV: ${VR_STATUS_LABEL[r.vrStatus] || r.vrStatus}` : '', doc: r.docStatus || '' });
    }
    for (const r of s._feus || []) {
      const periodNote = r.partialFrom ? `from ${erDM(r.partialFrom)} to ${erDM(r.partialTo)}` : '';
      out.push({ ...s, report: `FEU: ${erDetailStatus(r.status)}`, period: r.period, periodNote, er: '', erStatus: '', _er: null, _feu: r, mp: '',
        _feuVerifier: (s._assignments || []).find(a => a.regime === 'FuelEu')?.verifierName || '' });
    }
  }
  return out.map((r, i) => (r.key === i ? r : { ...r, key: i }));
}

// My Fleet: her geminin MRV emisyon raporları (s._ers, en yeni dönem önce) + son raporun durumu (gemi sayfası özeti)
async function applyReportStatuses() {
  try {   // MP Status: geminin güncel MRV izleme planı
    const { plans } = await api.monitoringPlans();
    const cur = new Map();
    for (const p of plans || []) {
      if (!['Mrv', 'FuelEu'].includes(p.regime) || p.status === 'GuncelligiYitirdi') continue;
      const key = `${p.imo}|${p.regime}`, c = cur.get(key);
      if (!c || p.version > c.version) cur.set(key, p);
    }
    for (const s of SHIPS) if (s._imo) {
      const m = cur.get(`${s._imo}|Mrv`) || null, f = cur.get(`${s._imo}|FuelEu`) || null;
      s._mpPlans = { Mrv: m, FuelEu: f };
      const label = p => MP_STATUS_EN[p.status] || p.status;
      s.mp = m && f && label(m) === label(f) ? `MRV/FEU: ${label(m)}`
        : [m && `MRV: ${label(m)}`, f && `FEU: ${label(f)}`].filter(Boolean).join('\n');
    }
  } catch (e) { /* MP durumu boş kalsın */ }
  try {
    const { reports } = await api.emissionReports();
    const byShip = new Map(), feuByShip = new Map();
    for (const r of reports || []) {
      const m = r.regime === 'Mrv' ? byShip : r.regime === 'FuelEu' ? feuByShip : null;
      if (!m) continue;
      const k = String(r.imo);
      m.set(k, [...(m.get(k) || []), r].sort((a, b) => b.period - a.period));
    }
    let changed = false;
    for (const s of [...SHIPS, ...FORMER_SHIPS]) {
      if (!s._imo) continue;
      s._ers = byShip.get(String(s._imo)) || [];
      s._feus = feuByShip.get(String(s._imo)) || [];
      const r = s._ers[0];
      const report = r ? `MRV: ${erDetailStatus(r.status)}` : '';
      const period = r ? r.period : '';
      if (s.report !== report || s.period !== period) changed = true;
      Object.assign(s, { report, period, er: r ? erDetailStatus(r.status) : '', erStatus: r ? erDetailStatus(r.status) : '' });
    }
    return changed;
  } catch (e) { return false; }
}

async function enterPrivate(me) {
  // Add User ile oluşturulan kullanıcı ilk girişte parolasını değiştirmek zorunda (THETIS)
  if (me.mustChangePassword) return renderChangePassword(me);
  CURRENT_ME = me;
  SESSION_EXPIRED_NOTICE = false;
  startSessionWatch();
  PARTNERSHIPS = null;   // önceki oturumun ortaklık önbelleği taşınmasın
  applyUser(me);
  await loadCfgCompanies();
  await loadRealShips(me);
  if (!location.hash || location.hash.indexOf('#public') === 0) location.hash = ROLES[state.role].home;
  else route();
}
let PENDING_PW_USER = null;   // parolasını değiştirmesi gereken oturum
function renderChangePassword(me) {
  PENDING_PW_USER = me;
  document.body.classList.add('public');
  document.body.classList.toggle('pub-bare', true);
  if (location.hash !== '#public/change-password') history.replaceState(null, '', '#public/change-password');
  $('#view').innerHTML = `<section class="public-page login-page">
      <h2 class="pub-title">Change password</h2>
      <p>Welcome ${esc(me.fullName || me.userName || '')}. A new password is required at your first login. Please define your new password.</p>
      <form class="login-form" id="cpForm" novalidate><div class="login-grid cp-grid">
        <label for="cpCur">Current password</label><input id="cpCur" type="password" autocomplete="current-password">
        <label for="cpNew">New password</label><input id="cpNew" type="password" autocomplete="new-password">
        <label for="cpNew2">Retype password</label><input id="cpNew2" type="password" autocomplete="new-password">
        <span></span><div><button type="submit" class="btn" id="cpSave">Submit</button><button type="button" class="btn" id="cpOut">Logout</button>
          <p class="er-create-error" id="cpErr" role="alert" hidden></p></div>
      </div></form></section>`;
  $('#cpOut').onclick = () => { document.body.classList.remove('pub-bare'); doLogout(); };
  $('#cpForm').onsubmit = async e => {
    e.preventDefault();
    const err = $('#cpErr'), b = $('#cpSave');
    err.hidden = true; b.disabled = true;
    try {
      const fresh = await api.changePassword($('#cpCur').value, $('#cpNew').value, $('#cpNew2').value);
      PENDING_PW_USER = null;
      document.body.classList.remove('pub-bare');
      toast('Your password has been changed.');
      await enterPrivate(fresh);
    } catch (ex) { err.textContent = (ex && ex.message) || 'The password could not be changed.'; err.hidden = false; b.disabled = false; }
  };
  $('#cpCur').focus();
}
async function doLogout() {
  try { await api.logout(); } catch (e) {}
  // Çıkışta bellekteki tüm oturum verisi silinsin (H78): sayfa temiz yeniden yüklenir; Geri tuşu yalnız giriş ekranına döner
  CURRENT_ME = null;
  delete document.body.dataset.role;
  try { sessionStorage.clear(); } catch (e) { /* yok */ }
  location.replace(location.pathname + location.search + '#public/eumrv');
  location.reload();
}
// Oturum düştüyse (sunucu 401) kullanıcı giriş ekranına yönlendirilir (H77); giriş ekranı nedenini söyler
function sessionExpired() {
  if (!CURRENT_ME) return;
  CURRENT_ME = null;
  delete document.body.dataset.role;
  try { sessionStorage.setItem('mrvSessionExpired', '1'); } catch (e) { /* depolama yok */ }
  location.replace(location.pathname + location.search + '#public/login');
  location.reload();
}
window.addEventListener('mrv:unauthorized', sessionExpired);

// ---- Oturum süresi: bitmeden önce uyarı ("Devam et" süreyi yeniler, açık form korunur), bitince giriş ekranı ----
// Sunucu bitiş zamanını söyler (sorgu oturumu uzatmaz). Bilgisayar saati farklı olabileceği için kalan süre sunucu saatine göre.
const SESSION = { end: 0, warnMs: 300000, checking: false, dialog: null, timer: 0 };
// süre dolduğu için giriş ekranına gelindiyse açıklama: sayfa yüklenirken bir kez okunur, girişe kadar gösterilir
let SESSION_EXPIRED_NOTICE = false;
try { SESSION_EXPIRED_NOTICE = sessionStorage.getItem('mrvSessionExpired') === '1'; sessionStorage.removeItem('mrvSessionExpired'); } catch (e) { /* depolama yok */ }
async function sessionQuery(method = 'GET', path = '/api/auth/session') {
  try {
    const r = await window.fetch(path, { method, credentials: 'include' });
    if (r.status === 401) return null;
    if (!r.ok) return undefined;
    const j = await r.json();
    SESSION.end = Date.now() + (Date.parse(j.expiresAt) - Date.parse(j.now));
    SESSION.warnMs = j.warnSeconds * 1000;
    return j;
  } catch (e) { return undefined; }   // ağ hatası: bir sonraki turda yeniden denenir
}
const mmss = ms => { const s = Math.max(0, Math.ceil(ms / 1000)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; };
async function sessionTick() {
  if (!CURRENT_ME || !SESSION.end) return;
  const left = SESSION.end - Date.now();
  if (SESSION.dialog) {
    const el = document.getElementById('sesLeft'); if (el) el.textContent = mmss(left);
    if (left <= 0) sessionExpired();
    return;
  }
  if (left > SESSION.warnMs || SESSION.checking) return;
  // bu sırada başka sekmede ya da işlem yapılarak oturum uzamış olabilir: gerçek bitiş zamanı sorulur
  SESSION.checking = true;
  const info = await sessionQuery();
  SESSION.checking = false;
  if (info === null) return sessionExpired();
  if (info === undefined || SESSION.end - Date.now() > SESSION.warnMs || !CURRENT_ME) return;
  const w = modal('Session expiring', `<div class="ses-warn"><p>Your session will expire in:</p><p class="ses-left" id="sesLeft" aria-live="polite">${mmss(SESSION.end - Date.now())}</p>
      <p>Do you want to continue working?</p><p>If you continue, the information on this page is kept.</p></div>`,
    '<button type="button" class="btn" id="sesGo">Continue</button><button type="button" class="btn" id="sesOut">Logout</button>',
    { stacked: true, className: 'annual-fill-dialog ses-dialog' });
  SESSION.dialog = w;
  const done = () => { SESSION.dialog = null; w.close(); };
  $('#sesGo', w.el).onclick = async () => {
    const r = await sessionQuery('POST', '/api/auth/session/refresh');
    if (r === null) return sessionExpired();
    done(); toast('Your session has been extended.');
  };
  $('#sesOut', w.el).onclick = () => { done(); doLogout(); };
  $('#sesGo', w.el).focus();
  w.el.querySelectorAll('.modal-x').forEach(x => x.addEventListener('click', () => { SESSION.dialog = null; }));
}
function startSessionWatch() {
  sessionQuery();
  if (!SESSION.timer) SESSION.timer = window.setInterval(sessionTick, 1000);
}
function openLogin() {
  if (location.hash === '#public/login') renderLoginForm();
  else location.hash = '#public/login';
}
// demo hesaplarının (örnek veri) ekran adı İngilizce; Türkçesi sözlükte (tr-ui2.json)
const DEMO_NAMES = {
  'Şirket Yöneticisi': 'Company Administrator', 'Diğer Şirket Yöneticisi': 'Other Company Administrator',
  'Doğrulayıcı Yöneticisi': 'Verifier Administrator', 'İdare Yetkilisi': 'Authority Officer', 'Sistem İşletmecisi': 'System Operator',
};

// THETIS "Login form": Username, Password, I'm not a robot, unutulan parola/kullanıcı adı bağlantıları, Enter
function renderLoginForm() {
  document.querySelectorAll('#pubHeader nav.main a').forEach(a => a.classList.remove('active'));
  // demo kullanıcıları (yalnız geliştirmede): rol adı ayrı yazılır ki dil seçimine göre çevrilsin
  const demos = import.meta.env.DEV ? [['sirket', 'Company', 'Örnek Denizcilik A.Ş.'], ['digersirket', 'Company', 'Diğer Denizcilik A.Ş.'],
    ['dogrulayici', 'Verifier'], ['idare', 'Administering Authority'], ['sistem', 'System Administration']] : [];
  $('#view').innerHTML = `<section class="public-page login-page">
      <h2 class="pub-title">Login form</h2>
      ${SESSION_EXPIRED_NOTICE ? '<p class="lg-expired" role="status">Your session has expired. Please log in again.</p>' : ''}
      <form class="login-form" id="lgForm" novalidate><div class="login-grid">
        <label for="lgUser">Username</label><input id="lgUser" autocomplete="username" maxlength="256">
        <label for="lgPass">Password</label><input id="lgPass" type="password" autocomplete="current-password">
        <span></span><label class="reg-robot"><input type="checkbox" id="lgRobot" aria-label="I'm not a robot"><span>I'm not a robot</span></label>
        <span></span><div class="login-links">
          <a class="plink" href="#public/forgot-password">I have forgotten my password</a>
          <a class="plink" href="#public/forgot-username">I have forgotten my username</a></div>
        <span></span><div><button type="submit" class="btn" id="lgEnter" disabled>Enter</button>
          <p class="er-create-error" id="lgErr" role="alert" hidden></p></div>
      </div></form>
      ${demos.length ? `<div class="login-demo"><span>Demo users (password: Deneme!123)</span>${demos.map(([u, role, org]) =>
        `<button type="button" class="btn" data-u="${u}"><span>${role}</span>${org ? ` — ${org}` : ''}</button>`).join('')}</div>` : ''}
    </section>`;
  document.querySelectorAll('.login-page [data-info]').forEach(a => a.onclick = e => { e.preventDefault(); toast(a.dataset.info); });
  const enter = $('#lgEnter'), err = $('#lgErr');
  const sync = () => { enter.disabled = !($('#lgRobot').checked && $('#lgUser').value.trim() && $('#lgPass').value); };
  ['#lgUser', '#lgPass'].forEach(s => $(s).oninput = sync);
  $('#lgRobot').onchange = sync;
  const go = async (u, p) => {
    err.hidden = true; enter.disabled = true;
    try { const me = await api.login(u, p); await enterPrivate(me); }
    catch (ex) { err.textContent = (ex && ex.message) || 'Invalid username or password.'; err.hidden = false; sync(); }
  };
  $('#lgForm').onsubmit = e => { e.preventDefault(); if (!enter.disabled) go($('#lgUser').value.trim(), $('#lgPass').value); };
  document.querySelectorAll('.login-demo [data-u]').forEach(b => b.onclick = () => go(b.dataset.u, 'Deneme!123'));
  $('#lgUser').focus();
}
// Filoyu gerçek /api/fleet'ten yeniden yükle + grid'i tazele (atama/dönem değişince)
async function reloadFleet() {
  if (CURRENT_ME) await loadRealShips(CURRENT_ME);
  renderListPage('myfleet');
}
// Gemi ekle (yeni sorumluluk dönemi) → /api/fleet/ships
// Add ship (THETIS): IMO ile ara → gemi bilgisi, Ship and Company effect date, şirket, nature, legal scope;
// önceki şirketin doğrulanmış kısmi raporu varsa bilgilendirme → Confirm
const AS_PLURAL = (n, one, many) => `${n} ${n === 1 ? one : many}`;
function openAddShip() {
  const m = modal('Add ship', `<p class="as-intro">Companies shall submit Emission Reports for ships under their responsibility throughout
      the reporting period or for ships which they took responsibility during the reporting period</p>
    <div class="tabs as-tabs"><button type="button" class="active" data-as-tab="imo">Search by IMO number</button><button type="button" data-as-tab="file">Search by file</button></div>
    <div class="as-pane" data-as-pane="imo"><label for="asImo">IMO number</label><input id="asImo" autocomplete="off"></div>
    <div class="as-pane as-file" data-as-pane="file" hidden><label for="asFileName">Upload file <span class="as-help" title="Text or CSV file with the IMO numbers, one per line (a header line is allowed)">?</span></label>
      <div class="as-upload"><input id="asFileName" readonly><button type="button" class="btn" id="asBrowse">Browse...</button>
        <input id="asFile" type="file" accept=".txt,.csv,text/plain,text/csv" hidden></div></div>
    <p class="er-create-error" id="asErr" role="alert" hidden></p>`,
    '<button type="button" class="btn" id="asSearch">Search</button><button type="button" class="btn" id="asCancel">Cancel</button>',
    { className: 'mp-xml-dialog as-dialog' });
  const err = $('#asErr', m.el);
  const fail = t => { err.textContent = t; err.hidden = false; };
  let tab = 'imo';
  m.el.querySelectorAll('[data-as-tab]').forEach(b => b.onclick = () => {
    tab = b.dataset.asTab;
    m.el.querySelectorAll('[data-as-tab]').forEach(x => x.classList.toggle('active', x === b));
    m.el.querySelectorAll('[data-as-pane]').forEach(x => { x.hidden = x.dataset.asPane !== tab; });
    err.hidden = true;
  });
  $('#asCancel', m.el).onclick = m.close;
  $('#asBrowse', m.el).onclick = () => $('#asFile', m.el).click();
  $('#asFile', m.el).onchange = () => { $('#asFileName', m.el).value = $('#asFile', m.el).files[0]?.name || ''; };
  $('#asImo', m.el).onkeydown = e => { if (e.key === 'Enter') $('#asSearch', m.el).click(); };
  $('#asSearch', m.el).onclick = async () => {
    err.hidden = true;
    let imos;
    if (tab === 'imo') imos = $('#asImo', m.el).value.split(/[\s,;]+/).map(x => x.trim()).filter(Boolean);
    else {
      const f = $('#asFile', m.el).files[0];
      if (!f) return fail('Please select a file.');
      imos = (await f.text()).split(/[\s,;]+/).map(x => x.trim()).filter(x => /^\d+$/.test(x));
    }
    imos = [...new Set(imos)];
    if (!imos.length) return fail('Please enter an IMO number.');
    const bad = imos.filter(x => !/^\d{7}$/.test(x));
    if (bad.length) return fail(`Invalid IMO number: ${bad.slice(0, 5).join(', ')}`);
    const btn = $('#asSearch', m.el); btn.disabled = true;
    try {
      const results = await Promise.all(imos.map(imo => api.lookupShip(imo).then(r => ({ ...r, imo })).catch(() => ({ found: false, imo }))));
      m.close();
      openAddShipPreview(results);
    } catch (e) { fail((e && e.message) || 'Search failed'); btn.disabled = false; }
  };
  $('#asImo', m.el).focus();
}

function openAddShipPreview(results) {
  const today = todayISO();
  // THETIS: Config › Companies'te tanımlı şirketler (yoksa hesabın kurumu)
  const configured = [...new Set(cfgCompanies().map(c => c.name).filter(Boolean))];
  const org = configured[0] || CURRENT_ME?.organizationName || '';
  const companies = configured.length ? configured : [org].filter(Boolean);
  // THETIS 7.0.1: kapsam bazında — başka şirketin sahip olduğu kapsam "Ship claimed by other company for …"
  const SC_TEXT = { MrvEts: 'MRV/ETS', FuelEu: 'Fuel EU' };
  const scText = list => ['MrvEts', 'FuelEu'].filter(k => list.includes(k)).map(k => SC_TEXT[k]).join(' and ');
  const rows = results.map(r => {
    const claims = r.claims || [], mine = r.myScopes || [];
    const free = r.freeScopes || [];
    const addable = Boolean(r.found && free.length > 0);
    const claimed = claims.map(c => c.scope);
    const comment = !r.found ? 'Not found'
      : claimed.length ? `Ship claimed by other company for ${scText(claimed)}`
      : !free.length && mine.length ? 'Ship already in your fleet' : '';
    // ISM Company / Shipowner sütunları: "Fuel EU: Oceanix" (kapsam: şirket, niteliğine göre)
    const byNature = n => claims.filter(c => (c.nature || 'ISM Company').includes(n))
      .map(c => `${SC_TEXT[c.scope]}: ${c.company}`).join(', ');
    return { ...r, addable, free, claimed, comment, ism: byNature('ISM Company'), owner: byNature('Shipowner'), date: '', partials: r.partialReports || [] };
  }).sort((a, b) => a.imo.localeCompare(b.imo));
  const found = rows.filter(r => r.found).length;
  const readyMrv = rows.filter(r => r.free.includes('MrvEts')).length;
  const readyFeu = rows.filter(r => r.free.includes('FuelEu')).length;
  const partial = rows.filter(r => r.partials.length).length;
  const help = 'Date from which the company is responsible for the ship';
  const m = modal('Add ship preview', `<div class="as-counts">
      <p>${AS_PLURAL(found, 'ship', 'ships')} found</p>
      <p>${AS_PLURAL(rows.length - found, 'ship', 'ships')} not found</p>
      <p>${AS_PLURAL(readyMrv, 'ship', 'ships')} ready to be added to your MRV/ETS fleet</p>
      <p>${AS_PLURAL(readyFeu, 'ship', 'ships')} ready to be added to your Fuel EU fleet</p>
      <p>${AS_PLURAL(partial, 'ship has', 'ships have')} verified partial emissions report</p>
      <p>Please consult Comments column for details on ships not available to be added</p>
      <p class="gap">If available, please identify the company responsible for MRV/ETS and/or for Fuel EU legal scope, the nature of the company and the effect date.</p>
      <p class="gap">Ship details may not be up-to-date. Please add ships if and only if the IMO number is correct.</p></div>
    <div class="as-grid-wrap"><table class="grid as-grid">
      <colgroup><col style="width:7%"><col style="width:10%"><col style="width:9%"><col style="width:9%"><col style="width:11%"><col style="width:10%"><col style="width:10%"><col style="width:9%"><col><col style="width:9%"></colgroup>
      <thead><tr><th>IMO <span class="arrow">↑</span></th><th>Name</th><th>Flag</th><th>Ship type</th><th>ISM Company</th><th>Shipowner</th>
        <th>Ship in compa… effect date * <span class="as-help" title="${help}" aria-label="${help}">?</span></th><th>Source</th><th>Comments</th><th></th></tr></thead>
      <tbody id="asRows"></tbody></table>
      <div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a><span class="right" id="asCount"></span></div></div>
    <div class="as-form">
      <label for="asCo">Company taking responsibility *</label><select id="asCo">${companies.map(c => `<option${c === org ? ' selected' : ''}>${esc(c)}</option>`).join('')}</select>
      <label>Nature of the Company *</label>${msHtml('asNature', ['ISM Company', 'Shipowner'], [])}
      <label>Under the legal scope *</label>${msHtml('asScope', ['Fuel EU', 'MRV/ETS'], [])}<span></span><span></span>
    </div>
    <p class="er-create-error" id="asErr2" role="alert" hidden></p>`,
    `<span><button type="button" class="btn" id="asAdd" disabled>Add ships found</button>${rows.some(r => !r.found)
      ? '<button type="button" class="btn" id="asNotFound">Report ships not found</button>' : ''}</span><button type="button" class="btn" id="asClose">Close</button>`,
    { className: 'mp-xml-dialog as-preview' });
  const el = m.el;
  const nature = $('#asNature', el), scope = $('#asScope', el);
  // seçilen kapsamlardan en az biri boş olan gemiler eklenir
  const scopeKeys = () => msValues(scope).map(x => x === 'Fuel EU' ? 'FuelEu' : 'MrvEts');
  const toAdd = () => rows.filter(r => r.addable && scopeKeys().some(k => r.free.includes(k)));
  const valid = () => {
    const add = toAdd();
    // B22: devir tarihi önceki şirketin sorumluluğunun bittiği günden önce olamaz
    return add.length > 0 && add.every(r => r.date && r.date <= today && (!r.lastEndDate || r.date >= r.lastEndDate))
      && $('#asCo', el).value && msValues(nature).length && msValues(scope).length;
  };
  const sync = () => { $('#asAdd', el).disabled = !valid(); };
  const draw = () => {
    $('#asRows', el).innerHTML = rows.length ? rows.map((r, i) => `<tr>
        <td>${esc(r.imo)}</td><td class="ell" title="${esc(r.name || '')}">${esc(r.name || '')}</td><td>${r.flag ? flag(r.flag) : ''}</td>
        <td class="ell" title="${esc(r.shipType || '')}">${esc(r.shipType || '')}</td>
        <td class="ell" title="${esc(r.ism)}">${esc(r.ism)}</td><td class="ell" title="${esc(r.owner)}">${esc(r.owner)}</td>
        <td>${r.addable ? `<input type="date" data-as-date="${i}" value="${esc(r.date)}" max="${today}"${r.lastEndDate ? ` min="${esc(r.lastEndDate)}" title="On or after ${esc(fmtDMY(r.lastEndDate))} (end of the previous company's responsibility)"` : ''}>` : ''}</td>
        <td>${r.found ? 'MRV-TR' : '-'}</td><td class="ell" title="${esc(r.comment)}">${esc(r.comment)}</td>
        <td>${r.claimed.length ? `<button type="button" class="btn split" data-as-act="${i}">Actions<i></i></button>` : ''}</td></tr>`).join('')
      : '<tr><td colspan="10" class="none">No records found!</td></tr>';
    $('#asCount', el).textContent = rows.length ? `Displaying 1 - ${rows.length} of ${rows.length}` : 'No data to display';
    el.querySelectorAll('[data-as-date]').forEach(inp => inp.oninput = inp.onchange = () => { rows[+inp.dataset.asDate].date = inp.value; sync(); });
    // THETIS: Actions › Report ship in wrong company for MRV/ETS | Fuel EU | MRV/ETS and Fuel EU (sahiplenilmiş kapsamlar)
    el.querySelectorAll('[data-as-act]').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const r = rows[+b.dataset.asAct];
      const opts = [...r.claimed.map(k => [k]), ...(r.claimed.length > 1 ? [['MrvEts', 'FuelEu']] : [])];
      popup(b, opts.map((o, j) => `<div class="item" data-go="${j}">Report ship in wrong company for ${scText(o)}</div>`).join(''),
        go => openReportWrongCompany(r, opts[+go], scText(opts[+go])));
    });
  };
  [nature, scope].forEach(x => { bindMs(x); x.addEventListener('change', sync); });
  $('#asCo', el).onchange = sync;
  draw();
  $('#asClose', el).onclick = m.close;
  // THETIS: "Report ships not found" → "Ships not found were reported to the System Administrator for follow-up actions"
  if ($('#asNotFound', el)) $('#asNotFound', el).onclick = async () => {
    const b = $('#asNotFound', el); b.disabled = true;
    try {
      await api.reportShipsNotFound(rows.filter(r => !r.found).map(r => r.imo));
      const w = modal('Report ships not found', '<p class="as-nf-msg">Ships not found were reported to the System Administrator for follow-up actions</p>',
        '<button type="button" class="btn" id="asNfOk">OK</button>', { stacked: true, className: 'mp-xml-dialog as-report-dialog as-nf-dialog' });
      $('#asNfOk', w.el).onclick = w.close;
    } catch (e) { b.disabled = false; const er = $('#asErr2', el); er.textContent = (e && e.message) || 'The ships could not be reported.'; er.hidden = false; }
  };
  $('#asAdd', el).onclick = () => {
    const err = $('#asErr2', el); err.hidden = true;
    const scopes = msValues(scope);
    if (!scopes.length) { err.textContent = 'Please select the legal scope.'; err.hidden = false; return; }
    openConfirmAddShips(toAdd(), $('#asCo', el).value, m, scopes, msValues(nature).join(', '));
  };
}

// THETIS: "Report ship in wrong company for …" — önceki şirkete e-posta; "Notify me …" seçilirse gemi bırakılınca e-posta
function openReportWrongCompany(r, keys, label) {
  const email = CURRENT_ME?.email || '';
  const w = modal(`Report ship in wrong company for ${label}`, `<label class="l as-notify"><input type="checkbox" id="rwNotify" checked>
      Notify me to ${esc(email)} when the Ship is released from the current company</label>
    <p class="er-create-error" id="rwErr" role="alert" hidden></p>`,
    '<button type="button" class="btn" id="rwOk">Confirm</button><button type="button" class="btn" id="rwCancel">Cancel</button>',
    { stacked: true, className: 'mp-xml-dialog as-report-dialog' });
  $('#rwCancel', w.el).onclick = w.close;
  $('#rwOk', w.el).onclick = async () => {
    const b = $('#rwOk', w.el); b.disabled = true;
    try { await api.reportWrongCompany(r.imo, keys, $('#rwNotify', w.el).checked); w.close(); }
    catch (e) { const er = $('#rwErr', w.el); er.textContent = (e && e.message) || 'The report could not be sent.'; er.hidden = false; b.disabled = false; }
  };
}
function openConfirmAddShips(ships, company, preview, scopes = ['MRV/ETS'], nature = '') {
  const scopeText = [...scopes].sort().reverse().join(', ');
  const scopeKeys = scopes.map(x => x === 'Fuel EU' ? 'FuelEu' : 'MrvEts');
  const ov = preview.el.closest('.overlay') || preview.el; ov.style.display = 'none';
  const dmy = d => d ? `${d.slice(8, 10)}-${d.slice(5, 7)}-${d.slice(0, 4)}` : '';
  const feuOnly = !scopes.includes('MRV/ETS');
  const verified = r => {
    if (feuOnly) return 'No Verified FEU Report for the year of the effect date';
    const year = +r.date.slice(0, 4);
    const p = r.partials.find(x => +x.period === year);
    return p ? `${p.period}${p.fromDate ? ` (from ${erDM(p.fromDate)} to ${erDM(p.toDate)})` : ''}` : 'No Verified MRV ER for the year of the effect date';
  };
  // eklenecek kapsamlar gemi bazında (yalnız boş olanlar)
  const shipScopes = r => scopeKeys.filter(k => !r.free || r.free.includes(k));
  const shipScopeText = r => [...shipScopes(r)].sort().reverse().map(k => k === 'FuelEu' ? 'Fuel EU' : 'MRV/ETS').sort().reverse().join(', ');
  const n = ships.length;
  const c = modal('Confirm addition of ship', `<div class="as-confirm">
      <p>Please confirm the addition of ${AS_PLURAL(n, 'ship', 'ships')} to your fleet for the company <b>${esc(company)}</b> in the scope of ${esc(scopeText)}.</p>
      <p>As the emission before effect date are of the responsibility of the previous company, if the expected verified emissions are missing, please
        contact the previous company to rectify the missing data <b>before adding the relevant ship(s) to your fleet</b>. Once in your Fleet, the
        previous company will not be able to report the missing data.</p>
      <p>For ships where a verified report has been entered for the year of the effect date, the report of the previous company will be available in
        the "Docs" tab and the correspondent emissions records entered under the ship page.</p></div>
    <table class="grid as-grid"><thead><tr><th>IMO <span class="arrow">↑</span></th><th>Name</th><th>Legal Scopes to be added</th><th>Effect Date</th>
      <th>${feuOnly ? 'Verified Fuel EU Report for the year of the effect date' : 'Verified MRV ER for the year of the effect date'}</th></tr></thead>
      <tbody>${ships.map(r => `<tr><td>${esc(r.imo)}</td><td>${esc(r.name || '')}</td><td>${esc(shipScopeText(r))}</td><td>${dmy(r.date)}</td>
        <td class="ell" title="${esc(verified(r))}">${esc(verified(r))}</td></tr>`).join('')}</tbody></table>
    <div class="pager">${pagerHtml(1, 1)}<a class="exp">PDF</a><a class="exp">XLS</a><a class="exp">CSV</a><span class="right">Displaying 1 - ${n} of ${n}</span></div>
    <p class="er-create-error" id="asErr3" role="alert" hidden></p>`,
    '<button type="button" class="btn" id="asConfirm">Confirm</button><button type="button" class="btn" id="asBack">Close</button>',
    { stacked: true, className: 'mp-xml-dialog as-confirm-dialog' });
  const back = () => { c.close(); ov.style.display = ''; };
  $('#asBack', c.el).onclick = back;
  $('.modal-x', c.el) && ($('.modal-x', c.el).onclick = back);
  $('#asConfirm', c.el).onclick = async () => {
    const b = $('#asConfirm', c.el); b.disabled = true;
    const err = $('#asErr3', c.el); err.hidden = true;
    try {
      for (const r of ships)
        await api.registerShip({ imo: r.imo, name: r.name, shipType: r.shipType || undefined, flag: r.flag || undefined, effectiveDate: r.date,
          scopes: shipScopes(r), nature: nature || undefined, companyName: company || undefined });
      c.close(); preview.close();
      await reloadFleet();
    } catch (e) { err.textContent = (e && e.message) || 'Could not add the ship'; err.hidden = false; b.disabled = false; }
  };
}
// Doğrulayıcı ata → yalnız o rejimde AKTİF 'Yetkili' kuruluşlar listelenir
async function openAssignVerifier(s) {
  let verifiers = [];
  try { verifiers = (await api.authorizedVerifiers()).verifiers || []; } catch (e) {}
  if (!verifiers.length) { toast('No accredited verifier is available for assignment.'); return; }
  const regimesFor = id => (verifiers.find(v => v.id === id) || {}).regimes || [];
  const body = `
    <div class="form-row"><label for="avVer">Verifier</label><div class="fr-field"><select id="avVer">${verifiers.map(v => `<option value="${v.id}">${esc(v.name)}</option>`).join('')}</select></div></div>
    <div class="form-row"><label for="avReg">Regime</label><div class="fr-field"><select id="avReg"></select></div></div>
    <p id="avErr" style="color:#b13a60;margin:6px 0 0;min-height:16px"></p>`;
  const m = modal(`Assign verifier — ${esc(s.name)}`, body, `<button class="btn dark" id="avGo">Assign</button><button class="btn" id="avCancel">Close</button>`);
  const fillReg = () => { $('#avReg').innerHTML = regimesFor($('#avVer').value).map(rg => `<option value="${rg}">${rg}</option>`).join(''); };
  $('#avVer').onchange = fillReg; fillReg();
  $('#avCancel').onclick = m.close;
  $('#avGo').onclick = async () => {
    try { await api.assignVerifier(s._imo, $('#avVer').value, $('#avReg').value); m.close(); await reloadFleet(); toast('Verifier assigned'); }
    catch (e) { $('#avErr').textContent = (e && e.message) || 'The verifier could not be assigned.'; }
  };
}

$('#logoutBtn').onclick = () => doLogout();
$('#pubLogin').onclick = e => { e.stopPropagation(); openLogin(); };
$('#menuBtn').onclick = e => { e.stopPropagation(); popup(e.currentTarget, '<div class="item" data-go="logout">Logout</div>', k => { if (k === 'logout') doLogout(); }); };

// Açılışta gerçek oturumu sor: varsa özel alan, yoksa public + giriş
api.me().then(me => {
  if (me) enterPrivate(me);
  else { if (!location.hash) location.hash = '#public/eumrv'; route(); }
}).catch(() => route());
}
