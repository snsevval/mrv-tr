// MRV-TR backend Web API istemcisi. Çerez tabanlı kimlik → credentials: 'include'.

// Modül içindeki tüm çağrılar bu sarmalayıcıdan geçer: oturum düşünce (401) arayüze haber verilir (H77).
// Giriş, oturum sorgusu, kayıt ve parola kurtarma uçları hariç (orada 401 beklenen bir yanıttır).
const PUBLIC_API = /\/api\/(auth\/(me|login|logout|forgot-password|forgot-username|reset-password)|registration)/
// Sunucuya ulaşılamıyor (ağ hatası ya da önündeki vekil sunucunun 502/503/504'ü): arayüz sessizce eski / prototip veriyle devam
// etmez, her ekranda uyarı gösterir (mrv:offline); ilk başarılı yanıtta uyarı kalkar (mrv:online).
export const OFFLINE_MESSAGE = 'The server could not be reached. Check your connection and try again; the data on the screen may be out of date.'
let offline = false
function setOffline(value: boolean) {
  if (offline === value) return
  offline = value
  window.dispatchEvent(new Event(value ? 'mrv:offline' : 'mrv:online'))
}
async function fetch(input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  let r: Response
  try {
    r = await window.fetch(input, init)
  } catch (e) {
    if ((e as Error)?.name === 'AbortError') throw e
    setOffline(true)
    throw Object.assign(new Error(OFFLINE_MESSAGE), { status: 0, offline: true })
  }
  setOffline([502, 503, 504].includes(r.status))
  if (r.status === 401) {
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url
    if (!PUBLIC_API.test(url)) window.dispatchEvent(new Event('mrv:unauthorized'))
  }
  return r
}

// Eşzamanlı düzenleme koruması (sunucu: Api/Hosting/Concurrency.cs): rapor ve plan yanıtlarındaki sürüm etiketi (ETag)
// saklanır, aynı kayda giden değişiklik isteğine "ben bu sürümü düzenliyordum" (If-Match) olarak eklenir. Kayıt bu arada
// başkası tarafından değiştirildiyse sunucu 412 döner ve kullanıcı yenilemesi istenir; değişiklik sessizce ezilmez.
const VERSIONED = /^\/api\/(?:emission-reports|monitoring-plans)\/([0-9a-f-]{36})(?:\/|$)/i
const versions = new Map<string, string>()
const nativeFetch = window.fetch.bind(window)
window.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
  const url = new URL(typeof input === 'string' ? input : input instanceof URL ? input.href : input.url, location.origin)
  const id = url.pathname.match(VERSIONED)?.[1]?.toLowerCase()
  const method = (init?.method ?? (input instanceof Request ? input.method : 'GET')).toUpperCase()
  if (id && method !== 'GET' && versions.has(id)) {
    const headers = new Headers(init?.headers ?? (input instanceof Request ? input.headers : undefined))
    headers.set('If-Match', versions.get(id)!)
    init = { ...init, headers }
  }
  const res = await nativeFetch(input, init)
  const tag = res.headers.get('ETag')
  if (id && tag) versions.set(id, tag)
  return res
}

export type Workspace = 'Sirket' | 'Dogrulayici' | 'YetkiliIdare' | 'SistemYonetimi'
export type Regime = 'Mrv' | 'Ets' | 'Dcs' | 'FuelEu'

export interface Me {
  userId: string
  userName: string
  fullName?: string
  organizationId: string
  organizationName?: string
  workspace: Workspace
  orgRole: string
  detailsPending?: boolean
  accreditationPending?: boolean
  mustChangePassword?: boolean
  createdUser?: boolean
  city?: string | null
  country?: string | null
  flagState?: boolean
}

export interface Ship {
  id: string
  imo: string
  name: string
  shipType?: string
  flag?: string
}

export interface VrVersion {
  id: string
  version: number
  createdAt: string
  createdBy: string
  entityName: string
  editedAt: string
  editedBy: string
  erStatus: string
  status: 'PendingErAssessment' | 'Unsatisfactory' | 'Satisfactory'
  mpReference: string | null
  mpNotInThetis: boolean
  erReference: string
  vrDate: string
  vrSignatory: string | null
  standardsUsed: string | null
  docIssueDate: string | null
  docExpiryDate: string | null
  docSignatory: string | null
  observations: string | null
  leadAuditor?: string | null
  auditors?: string | null
  allIssues: string | null
  procedures: string | null
  changes: string | null
  verificationStatement: string | null
  uncorrected: string | null
  recommendations: string | null
  misstatements: number
  nonConformities: number
  docStatus: 'Valid' | 'Expired' | null
}
export interface IcbInputs { icb: number | null; bankedSurplus: number; advanceSurplus: number; penaltyYears: number; nonCompliantPortCalls: number }
export interface IcbVersion extends IcbInputs {
  id: string; reportId: string; version: number; partial: boolean; period: number; status: 'Valid' | 'Invalid'
  createdAt: string; createdBy: string; entityName: string; observations: string | null
  ghgIntensity: number; energyExclOps: number; energyRfnbo: number; energyOps: number; energySse: number; icb: number
}
export interface IcbInfo { canEdit: boolean; canGenerate: boolean; partial: boolean; inputs: IcbInputs | null; versions: IcbVersion[] }
export interface VrInfo {
  regime?: string
  canEdit: boolean
  erStatus: string
  vrStatus: VrVersion['status']
  erReference: string
  docExpiryDate: string
  mpReferences: string[]
  signatories: string[]
  versions: VrVersion[]
  period: number
  ship: { imo: string; name: string; shipType: string | null; flag: string | null }
  company: { name: string; address: string | null; city: string | null; country: string | null; ppb: string | null; number: string | null } | null
  verifier: { name: string; address: string | null; city: string | null; country: string | null; ppb: string | null; nab: string | null; accreditationNumber: string | null; logo: string | null } | null
}
export interface ReportFinding {
  id: string
  number: number
  finding: 'Misstatement' | 'NonConformity'
  regulationReference: string | null
  status: 'Open' | 'Closed'
  description: string
  reportedAt: string
  reportedBy: string
  editedAt: string | null
  editedBy: string | null
  /** İlgili sefer / liman kalışı kaydı (opsiyonel) ve kısa etiketi: "V031 · NLRTM · 10.03–11.03.2026" */
  voyageId?: string | null
  voyage?: string | null
  /** Şirketten istenen ve son tarihi (opsiyonel) */
  requestedAction?: string | null
  dueDate?: string | null
  /** Bulguyu kaydeden kurum: 'Dogrulayici' | 'Sirket' (eski kayıtlarda boş) */
  reportedByType?: string | null
  reportedByOrg?: string | null
}
/** Bir sefere bağlı bulgu ve raporu (harita kartı, sefer paneli) */
export interface VoyageFinding { reportId: string; regime: string; period: number; reportStatus: string; finding: ReportFinding }
export interface AccreditationEvent { at: string; user: string; entity: string; status: string | null }
export interface Accreditation {
  id: string
  verifierId: string
  number: string
  nab: string
  accreditationDate: string
  observations: string | null
  deactivatedAt?: string | null
  deactivatedBy?: string | null
  status: string | null
  active: boolean
  notifiedAt: string | null
  history: AccreditationEvent[]
}
export interface AdminAccreditation extends Omit<Accreditation, 'verifierId'> {
  verifier: string
  verifierNumber: string | null
  verifierCountry: string | null
}

export interface ConfigVerifier {
  id: string
  number: string | null
  name: string
  address: string | null
  city: string | null
  country: string | null
  principalPlaceOfBusiness: string | null
  logo: string | null
  registeredBy: string | null
  accreditationBody: string | null
  accreditationNumber: string | null
  companiesPartnerships: number
  shipsUnderAssessment: number
  accredited: boolean
  accreditationStatus?: string | null
}

export interface ShipsResponse {
  workspace: string
  count: number
  ships: Ship[]
}

export interface Assignment {
  id: string
  verifierId: string
  verifierName: string
  regime: Regime
}

export interface FleetShip extends Ship {
  assignments: Assignment[]
  /** Şirketin üstlendiği yasal kapsamlar: MrvEts / FuelEu */
  scopes?: string[]
  /** Her kapsamı üstlenen şirket (THETIS Company sütunu) */
  scopeCompanies?: { scope: string; company: string; mine: boolean; effectiveDate: string }[]
}

export interface FleetResponse {
  count: number
  ships: FleetShip[]
  /** Filodan çıkarılmış gemiler (THETIS "In Fleet = No") */
  formerShips?: Omit<FleetShip, 'assignments'>[]
}

export interface Partnership {
  id: string
  companyRef: string
  companyName: string
  verifierId: string | null
  number: string
  name: string
  country: string
  accreditation: string
  accreditationNumber: string
  nab: string
  companyNumber: string
  companyCountry: string
  observation: string
  status: 'Pending' | 'Established' | 'Rejected' | 'Cancelled' | 'Terminated' | 'Revoked'
  companyNature?: string
  companyAddress?: string
  companyPpb?: string
  registeredBy?: string | null
  history: { at: string; user: string; entity: string; action: string; status: string; observation: string }[] | null
  requestedAt: string
  respondedAt: string | null
  noticeDismissed: boolean
  companyOrg: string | null
}

export interface ConfigUser {
  id: string
  userName: string
  name: string
  email: string
  lastLogin?: string
  expiryDate?: string
  status: string
  created: boolean
  createdAt?: string
  telephone?: string
  address?: string
  city?: string
  country?: string
  website?: string
  notifications?: number[]
  editable?: boolean
  // THETIS Flag State: kullanıcının bayrakları · kayıtlı kullanıcının sistem yöneticisi onayı
  flags?: string[] | null
  confirmedBy?: { by: string; at: string } | null
}

export interface ShipLookup {
  found: boolean
  imo?: string
  name?: string
  shipType?: string
  flag?: string
  inActiveFleet?: boolean
  inMyFleet?: boolean
  freeScopes?: string[]
  // THETIS: başka şirketin aktif sahip olduğu kapsamlar (ISM Company / Shipowner, Comments) · benim kapsamlarım
  claims?: { scope: string; company: string; nature?: string | null }[]
  myScopes?: string[]
  lastCompany?: string | null
  lastEndDate?: string | null
  partialReports?: { period: number; company: string; status: string; fromDate?: string | null; toDate?: string | null }[]
}

export interface AuthorizedVerifier {
  id: string
  name: string
  regimes: Regime[]
  number?: string | null
  address?: string | null
  city?: string | null
  country?: string | null
  principalPlace?: string | null
  nab?: string | null
  accreditationNumber?: string | null
  registeredBy?: string | null
}

// M3 — ortak faaliyet kaydı (sefer) + izlenebilir hesap
export interface VoyageFuel {
  fuelKey: string
  /** ton; null = henüz bilinmiyor (sefer hesaplanmaz), 0 = ölçülmüş sıfır */
  mass: number | null
  machine?: string
  category?: string
  redII?: boolean
  portActivity?: string
}
export interface VoyageInput {
  departurePort?: string
  arrivalPort?: string
  departureDate: string
  arrivalDate: string
  departureTime?: string
  arrivalTime?: string
  portActivity?: string
  portCountry?: string
  /** Liman kalışı (tek liman); kategori sunucuda hesaplanır */
  portStay?: boolean
  distanceNm?: number
  seaHours?: number
  etsYear: number
  iceClass: boolean
  fuels: VoyageFuel[]
  /** Düzeltmede: formun açıldığı veri sürümü (başkası bu arada düzelttiyse 409 stale_version) ve gerekçe */
  dataVersion?: number
  reason?: string
}
/** Kural profili sürümü */
export interface RegimeProfileSummary {
  id: string; regime: string; version: number; ruleVersion: string
  state: 'Draft' | 'PendingApproval' | 'Rejected' | 'Scheduled' | 'InForce' | 'Superseded'
  validFrom: string; validTo: string | null; preparedBy: string | null; preparedAt: string | null; approvedBy: string | null; approvedAt: string | null
  rejectReason: string | null; legalBasis: string | null; factorSource: string; methodVersion: string
}
export interface RegimeProfileParameters {
  fuels: Record<string, { label: string; co2: number; ch4: number; n2o: number; methane: boolean }>
  methaneSlip: Record<string, number>; coverage: Record<string, number>; phaseIn: Record<string, number>; nonCo2FromYear: number; iceFactor: number
}
export interface RegimeProfileDetail { profile: RegimeProfileSummary; gwpCh4: number; gwpN2o: number; parameters: RegimeProfileParameters; canEdit: boolean; canApprove: boolean }
/** Liman sözlüğü (UN/LOCODE) */
export interface PortEntry { locode: string; name: string; countryCode: string; country: string; isEea: boolean; latitude: number | null; longitude: number | null }
export interface PortCountry { code: string; name: string; isEea: boolean }
export interface RecordVoyageResult {
  id: string
  dataVersion: number
  snapshotHash: string | null
  records: { regime: Regime; total: number; period: number; scopeNote: string }[]
}
export interface VoyageRecord {
  regime: Regime
  total: number
  period: number
  scopeNote: string
  ruleVersion: string
  methodVersion: string
  factorSource: string
  inputHash: string
  computedAt: string
}
export interface VoyageItem {
  id: string
  departurePort: string
  arrivalPort: string
  departureDate: string
  arrivalDate: string
  departureTime?: string | null
  arrivalTime?: string | null
  portActivity?: string | null
  portCountry?: string | null
  distanceNm: number | null
  seaHours?: number | null
  iceClass?: boolean
  /** mass: null = henüz bilinmiyor, 0 = ölçülmüş sıfır */
  fuels: { fuelKey: string; mass: number | null; category: string; machine: string; portActivity?: string | null; redII?: boolean }[]
  /** Yalnız güncel hesaplar (düzeltilen seferin önceki hesapları kayıtlı, güncel değil) */
  records: VoyageRecord[]
  /** Limanın sözlükteki adı (kod sözlükteyse) */
  departurePortName?: string | null
  arrivalPortName?: string | null
  /** Veri sürümü: her düzeltmede bir artar */
  dataVersion: number
  updatedAt?: string | null
  /** false: en az bir yakıt miktarı henüz bilinmiyor — sefer hesaplanmadı, dönemin raporu gönderilemez */
  complete: boolean
  /** Şirketin sefer numarası (ör. V024); taslaktan gelen kayıtta dolu */
  voyageNo?: string | null
}
/** Tank ölçümü (ROB) ve yakıt ikmali — haritada beyan ile tank hesabının karşılaştırması */
export interface TankSoundingItem { measuredAt: string; fuelKey: string; robTonnes: number; source: string; reference: string | null }
export interface BunkerDeliveryItem { deliveredAt: string; port: string; portName: string | null; fuelKey: string; massTonnes: number; documentNo: string | null }
export interface FuelStockResponse { soundings: TankSoundingItem[]; bunkers: BunkerDeliveryItem[] }
/** Sefer taslağı (şirket sisteminden gelen veri): her alan kaynağı ve durumuyla */
export interface VoyageDraftField { key: string; value: string | null; source: 'system' | 'file'; sourceDetail: string | null; status: 'auto' | 'unknown' | 'file' }
export interface VoyageDraftItem {
  id: string; imo: string; shipName: string; voyageNo: string; connection: string; simulated: boolean; receivedAt: string
  status: 'Taslak' | 'Onaylandi'; preparedBy: string | null; approvedBy: string | null; approvedAt: string | null
  ready: boolean; approveBlock: string | null; fields: VoyageDraftField[]; portNames: Record<string, string>
}
export interface VoyagesResponse {
  count: number
  voyages: VoyageItem[]
}

export interface AnnualEmissionPeriod {
  period: number
  fromDate: string
  toDate: string
}

export interface AnnualEmissionManualRow {
  fuelKey: string
  mass: number
  machine: string
  category: string
  report: string
  activity?: string
  sourceType?: string
  sourceName?: string
  diff?: string
}

export interface AnnualEmissionGas {
  ch4: number
  co2: number
  n2o: number
}

export interface AnnualEmissionMeasurements {
  regularDistanceNm?: number | null
  iceDistanceNm?: number | null
  regularSeaHours?: number | null
  iceSeaHours?: number | null
  anchorageHours?: number | null
  transportWorkMass?: number | null
}

export interface AnnualEmissionTotalsOverrides {
  mrv?: Record<string, Partial<AnnualEmissionGas>>
  ets?: Record<string, Partial<AnnualEmissionGas>>
  ccs?: Record<string, { storage?: number; utilisation?: number }>
}

export interface AnnualEmissionRow {
  fuelKey: string
  amount: number
  sourceClass: string
  category: string
  activity: string
  report: string
  sourceType?: string
  sourceName?: string
  diff?: string
  ef: string
  mrv: number
  ets: number
  dcs: number
  manual?: boolean
  sourceKey?: string | null
  mrvGas?: AnnualEmissionGas | null
  etsGas?: AnnualEmissionGas | null
}

export interface AnnualEmissionInput extends AnnualEmissionPeriod {
  partial: boolean
  discriminateIce: boolean
  sourceIds: string[]
  manualRows: AnnualEmissionManualRow[]
  automaticFill?: boolean
  excludedSourceKeys?: string[]
  measurements?: AnnualEmissionMeasurements
  totalsOverrides?: AnnualEmissionTotalsOverrides
}

export interface AnnualEmissionDetails extends AnnualEmissionInput {
  id?: string
  rows: AnnualEmissionRow[]
  distanceNm: number | null
  seaHours: number | null
  recordedAt?: string | null
  emissionReportStatus?: ErStatus | null
  company?: string | null
}

export interface AnnualEmissionsResponse {
  items: AnnualEmissionDetails[]
  availablePeriods?: number[]
}

// M4 — İzleme Planı + durum makinesi (rapor Tablo 26)
export type MpStatus =
  | 'Taslak' | 'Dogrulayicida' | 'Degerlendirildi' | 'Revizyonda' | 'GuncelligiYitirdi' | 'IdareyeSunuldu' | 'Eskidi' | 'Silindi'
export interface MpEvent {
  from: MpStatus
  to: MpStatus
  trigger: string
  actorOrgType: string
  actorOrgName?: string
  actorUserName?: string | null
  rejected: boolean
  note?: string
  at: string
}
export interface MpPlan {
  id: string
  imo: string
  shipName: string
  regime: Regime
  version: number
  status: MpStatus
  title?: string
  createdAt?: string
  updatedAt: string
  availableTriggers?: string[]
  terminal?: boolean
  events?: MpEvent[]
  equipment?: MeasuringEquipment[]
  sources?: ReportEmissionSource[]
  canEditEquipment?: boolean
  companyName?: string | null
  verifierName?: string | null
  creationDate?: string
  documentVersions?: MpDocumentVersion[]
  sections?: Record<string, unknown> | null
}
export interface MpDocumentVersion {
  id: string
  number: number
  version: string
  at: string
  status: MpStatus
  userName?: string | null
  entityType: string
  entityName?: string | null
  observations?: string | null
  canEdit: boolean
}
export interface MpListResponse {
  count: number
  plans: MpPlan[]
}

export interface MeasuringEquipmentInput {
  name: string
  appliedTo: string
  technicalDescription: string
}

export interface MeasuringEquipment extends MeasuringEquipmentInput {
  id: string
}

export interface MeasuringEquipmentUpdate {
  items: MeasuringEquipment[]
  added: number
}

export interface ReportEmissionSourceInput {
  number: string
  identification: string
  sourceClass: string
  fuelTypes: string
  monitoringMethod: string
  equipmentDescription: string
  uncertainty: string
  technicalDescription: string
  // MRV MP "CO₂ emission source" penceresi
  sourceType?: string
  name?: string
  identificationNumber?: string
  ratingPower?: number | null
  sfoc?: number | null
  installYear?: number | null
  uncertaintyBasis?: string
}

export interface ReportEmissionSource extends ReportEmissionSourceInput {
  id: string
}

export interface ReportEmissionSourceUpdate {
  items: ReportEmissionSource[]
  added: number
}

export interface MonitoringPlanDataImport extends MeasuringEquipmentUpdate {
  sources: ReportEmissionSource[]
}

// M5 — Emisyon Raporu + S1–S14 durum makinesi (rapor Tablo 57)
export type ErStatus =
  | 'Taslak' | 'Gonderildi' | 'Dogrulamada' | 'DuzeltmeIstendi'
  | 'OlumsuzSonuclandi' | 'Dogrulandi' | 'IdareyeSunuldu' | 'IdariKararVerildi'
export interface ErEvent {
  from: ErStatus
  to: ErStatus
  trigger: string
  stepCode: string
  revisionAfter: number
  actorOrgType: string
  actorOrgName?: string
  rejected: boolean
  note?: string
  at: string
}
export interface ErReport {
  id: string
  stale?: string | null
  imo: string
  shipName: string
  regime: Regime
  period: number
  revision: number
  status: ErStatus
  total: number
  editable?: boolean
  createdAt?: string
  updatedAt: string
  availableTriggers?: string[]
  events?: ErEvent[]
  sourceVoyages?: number
  company?: string | null
  verifier?: string | null
  shipType?: string | null
  flag?: string | null
  distanceNm?: number | null
  seaHours?: number | null
  fuelConsumption?: number | null
  canDelete?: boolean
  equipment?: MeasuringEquipment[]
  sources?: ReportEmissionSource[]
  canEditEquipment?: boolean
}
export interface ErListResponse {
  count: number
  reports: ErReport[]
}
export interface UploadResult {
  created: number
  failed: number
  errors: string[]
}

const opts: RequestInit = { credentials: 'include' }
const jsonPost = (body: unknown): RequestInit => ({
  ...opts,
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify(body),
})

// B24, H6, H73: ham "HTTP 400/403/404" yerine anlaşılır, mümkünse alan düzeyinde açıklama
const STATUS_TEXT: Record<number, string> = {
  400: 'Some values are not valid. Please check the fields and try again.',
  401: 'Your session has expired. Please log in again.',
  403: 'You are not allowed to perform this action.',
  404: 'The requested record was not found or is not available to you.',
  409: 'The action could not be completed in the current status.',
  412: 'This record was changed by someone else while you were editing it. Please reload the page and try again.',
  413: 'The file is too large.',
  429: 'Too many attempts. Please wait a minute and try again.',
  422: 'Some values are not valid. Please check the fields and try again.',
  500: 'An unexpected error occurred. Please try again later.',
  503: 'The service is temporarily unavailable. Please try again later.',
}
type ErrorBody = { message?: string; errors?: Record<string, string[]>; requestId?: string }
function errorText(status: number, b: ErrorBody | null): string {
  const text = baseErrorText(status, b)
  // Sunucu hatasında takip numarası: kullanıcı destek ekibine iletir, ilgili loglar bu numarayla bulunur
  return status >= 500 && b?.requestId ? `${text} (Error code: ${b.requestId})` : text
}
function baseErrorText(status: number, b: ErrorBody | null): string {
  if (b?.message) return b.message
  if (b?.errors && typeof b.errors === 'object') {
    // ASP.NET doğrulama yanıtı: alan adları ($.departureDate → departureDate)
    const fields = Object.keys(b.errors).map(k => k.replace(/^\$\.?/, '').replace(/^req\.?/i, '')).filter(Boolean)
    if (fields.length) return `Please check the following fields: ${[...new Set(fields)].join(', ')}.`
  }
  return STATUS_TEXT[status] ?? 'The action could not be completed. Please try again.'
}
async function ok<T>(r: Response): Promise<T> {
  if (!r.ok) {
    const b = await r.json().catch(() => null)
    throw Object.assign(new Error(errorText(r.status, b)), { status: r.status })
  }
  return (await r.json()) as T
}

export const api = {
  // Akreditasyon: doğrulayıcı kaydı girer; sistem yöneticisi durumu belirler
  async accreditations(verifierId: string): Promise<{ accreditations: Accreditation[] }> {
    return ok<{ accreditations: Accreditation[] }>(await fetch(`/api/config/verifiers/${encodeURIComponent(verifierId)}/accreditations`, opts))
  },
  async saveAccreditation(verifierId: string, body: Record<string, unknown>, id?: string): Promise<Accreditation> {
    const base = `/api/config/verifiers/${encodeURIComponent(verifierId)}/accreditations`
    return ok<Accreditation>(await fetch(id ? `${base}/${encodeURIComponent(id)}` : base, id ? { ...jsonPost(body), method: 'PUT' } : jsonPost(body)))
  },
  // E2: akreditasyon kaydı silinmez, pasifleştirilir
  async setAccreditationActive(verifierId: string, id: string, active: boolean): Promise<Accreditation> {
    return ok<Accreditation>(await fetch(`/api/config/verifiers/${encodeURIComponent(verifierId)}/accreditations/${encodeURIComponent(id)}/${active ? 'reactivate' : 'deactivate'}`, jsonPost({})))
  },
  async adminFlagStates(): Promise<{ flagStates: { id: string; name: string; country: string | null; city: string | null; confirmed: boolean; user: string | null;
    userName: string | null; email: string | null; telephone: string | null; activatedAt: string | null; status: 'Pending' | 'Confirmed' | 'Suspended' }[] }> {
    return ok(await fetch('/api/admin/flag-states', opts))
  },
  async confirmFlagState(id: string): Promise<void> {
    await ok(await fetch(`/api/admin/flag-states/${encodeURIComponent(id)}/confirm`, jsonPost({})))
  },
  async flagStateAction(id: string, action: 'reject' | 'suspend' | 'reactivate'): Promise<void> {
    await ok(await fetch(`/api/admin/flag-states/${encodeURIComponent(id)}/${action}`, jsonPost({})))
  },
  // H50: sistem yöneticisinin hesap yönetimi
  async adminUsers(): Promise<{ users: AdminUser[] }> {
    return ok<{ users: AdminUser[] }>(await fetch('/api/admin/users', opts))
  },
  async adminUserHistory(id: string): Promise<{ events: { at: string, action: string, byUserName: string, reason: string | null }[] }> {
    return ok(await fetch(`/api/admin/users/${encodeURIComponent(id)}/history`, opts))
  },
  /** action: suspend | reactivate | unlock | send-password-reset */
  async adminUserAction(id: string, action: string, reason?: string): Promise<{ status?: string, message?: string }> {
    return ok(await fetch(`/api/admin/users/${encodeURIComponent(id)}/${action}`, jsonPost({ reason })))
  },
  // H19 / H67: mesaj panosu ve duyurular
  async messages(): Promise<{ active: BoardMessage[], history: BoardMessage[] }> {
    return ok(await fetch('/api/messages', opts))
  },
  async dismissMessages(ids: string[]): Promise<{ dismissed: number }> {
    return ok(await fetch('/api/messages/dismiss', jsonPost({ ids })))
  },
  async announcements(): Promise<{ announcements: { id: string, level: string, text: string, audience: string, createdAt: string, byUserName: string, recipients: number }[] }> {
    return ok(await fetch('/api/admin/announcements', opts))
  },
  async announce(body: { text: string, level: string, audience: string }): Promise<{ id: string, recipients: number }> {
    return ok(await fetch('/api/admin/announcements', jsonPost(body)))
  },
  // Kural profilleri (rejim profili sürümleri): okuma herkese, taslak / onay sistem yönetimine
  async regimeProfiles(regime?: string): Promise<{ profiles: RegimeProfileSummary[] }> {
    return ok(await fetch(`/api/regime-profiles${regime ? `?regime=${encodeURIComponent(regime)}` : ''}`, opts))
  },
  async regimeProfile(id: string): Promise<RegimeProfileDetail> {
    return ok(await fetch(`/api/regime-profiles/${encodeURIComponent(id)}`, opts))
  },
  async createRegimeProfile(regime: string): Promise<RegimeProfileDetail> {
    return ok(await fetch('/api/admin/regime-profiles', jsonPost({ regime })))
  },
  async updateRegimeProfile(id: string, body: Record<string, unknown>): Promise<RegimeProfileDetail> {
    return ok(await fetch(`/api/admin/regime-profiles/${encodeURIComponent(id)}`, { ...jsonPost(body), method: 'PUT' }))
  },
  async regimeProfileAction(id: string, action: 'submit' | 'approve' | 'reject', reason?: string): Promise<RegimeProfileDetail> {
    return ok(await fetch(`/api/admin/regime-profiles/${encodeURIComponent(id)}/${action}`, jsonPost(action === 'reject' ? { reason } : {})))
  },
  async regimeProfileDiff(id: string): Promise<{ baseId: string | null; baseRuleVersion: string | null; changes: { parameter: string; old: string | null; new: string | null }[] }> {
    return ok(await fetch(`/api/admin/regime-profiles/${encodeURIComponent(id)}/diff`, opts))
  },
  async regimeProfileImpact(id: string): Promise<{ voyages: number; draftReports: number; lockedReports: number;
    reports: { id: string; ship: string; period: number; regime: string; status: string; locked: boolean }[] }> {
    return ok(await fetch(`/api/admin/regime-profiles/${encodeURIComponent(id)}/impact`, opts))
  },
  async adminAccreditations(): Promise<{ accreditations: AdminAccreditation[] }> {
    return ok<{ accreditations: AdminAccreditation[] }>(await fetch('/api/admin/accreditations', opts))
  },
  async setAccreditationStatus(id: string, status: string): Promise<void> {
    await ok(await fetch(`/api/admin/accreditations/${encodeURIComponent(id)}/status`, { ...jsonPost({ status }), method: 'PUT' }))
  },
  // Config > Verifiers (doğrulayıcı kurum künyesi)
  async configVerifiers(): Promise<{ canEdit: boolean; verifiers: ConfigVerifier[] }> {
    return ok<{ canEdit: boolean; verifiers: ConfigVerifier[] }>(await fetch('/api/config/verifiers', opts))
  },
  async saveConfigVerifier(v: Record<string, unknown>, id?: string): Promise<void> {
    await ok(await fetch(id ? `/api/config/verifiers/${encodeURIComponent(id)}` : '/api/config/verifiers',
      id ? { ...jsonPost(v), method: 'PUT' } : jsonPost(v)))
  },
  // ER "Verification Report revision" (VR + DoC)
  async verificationReports(id: string): Promise<VrInfo> {
    return ok<VrInfo>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/verification-reports`, opts))
  },
  async saveVerificationReport(id: string, body: Record<string, unknown>, vrId?: string): Promise<VrVersion> {
    const base = `/api/emission-reports/${encodeURIComponent(id)}/verification-reports`
    return ok<VrVersion>(await fetch(vrId ? `${base}/${encodeURIComponent(vrId)}` : base, vrId ? { ...jsonPost(body), method: 'PUT' } : jsonPost(body)))
  },
  async deleteVerificationReport(id: string, vrId: string): Promise<void> {
    const r = await fetch(`/api/emission-reports/${encodeURIComponent(id)}/verification-reports/${encodeURIComponent(vrId)}`, { ...opts, method: 'DELETE' })
    if (!r.ok) await ok(r)
  },
  // FuelEU Initial Compliance Balance (Energy GHG Intensity)
  async icb(id: string): Promise<IcbInfo> {
    return ok<IcbInfo>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/icb`, opts))
  },
  async saveIcbInputs(id: string, inputs: IcbInputs): Promise<void> {
    await ok(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/icb-inputs`, { ...jsonPost(inputs), method: 'PUT' }))
  },
  async resetIcbInputs(id: string): Promise<void> {
    const r = await fetch(`/api/emission-reports/${encodeURIComponent(id)}/icb-inputs`, { ...opts, method: 'DELETE' })
    if (!r.ok) await ok(r)
  },
  async generateIcb(id: string, body: Record<string, unknown>): Promise<IcbVersion> {
    return ok<IcbVersion>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/icb`, jsonPost(body)))
  },
  // ER "Misstatements or Non-conformities"
  async reportFindings(id: string): Promise<{ findings: ReportFinding[] }> {
    return ok<{ findings: ReportFinding[] }>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/findings`, opts))
  },
  async saveReportFinding(id: string, body: Record<string, unknown>, findingId?: string): Promise<ReportFinding> {
    const base = `/api/emission-reports/${encodeURIComponent(id)}/findings`
    return ok<ReportFinding>(await fetch(findingId ? `${base}/${encodeURIComponent(findingId)}` : base,
      findingId ? { ...jsonPost(body), method: 'PUT' } : jsonPost(body)))
  },
  async me(): Promise<Me | null> {
    const r = await fetch('/api/auth/me', opts)
    return r.ok ? ((await r.json()) as Me) : null
  },
  async login(username: string, password: string): Promise<Me> {
    return ok<Me>(await fetch('/api/auth/login', jsonPost({ username, password })))
  },
  async changePassword(currentPassword: string, newPassword: string, retypePassword: string): Promise<Me> {
    return ok<Me>(await fetch('/api/auth/change-password', jsonPost({ currentPassword, newPassword, retypePassword })))
  },
  async logout(): Promise<void> {
    await fetch('/api/auth/logout', { ...opts, method: 'POST' })
  },

  // Rol-genel görünür gemi listesi (sunucu süzer)
  async ships(): Promise<ShipsResponse> {
    return ok<ShipsResponse>(await fetch('/api/ships', opts))
  },

  // Şirket filosu (gemi + aktif doğrulayıcı atamaları)
  async fleet(): Promise<FleetResponse> {
    return ok<FleetResponse>(await fetch('/api/fleet/ships', opts))
  },
  async authorizedVerifiers(): Promise<{ verifiers: AuthorizedVerifier[] }> {
    return ok<{ verifiers: AuthorizedVerifier[] }>(await fetch('/api/fleet/verifiers', opts))
  },
  // THETIS Add ship › "Report ship in wrong company for …" (önceki şirkete e-posta; isteğe bağlı bırakılınca bildirim)
  // THETIS Add ship preview › "Report ships not found" (sistem yöneticisine)
  async reportShipsNotFound(imos: string[]): Promise<void> {
    await ok(await fetch('/api/fleet/ships/not-found', jsonPost({ imos })))
  },
  async reportWrongCompany(imo: string, scopes: string[], notify: boolean): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/wrong-company`, jsonPost({ scopes, notify })))
  },
  // THETIS C09: gemi sayfası › Ship › Edit (Ship Particulars + Owner) — sunucuda saklanır
  async updateShipParticulars(imo: string, body: { name: string; shipType: string; flag: string; particulars: unknown }): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/particulars`, { ...jsonPost(body), method: 'PUT' }))
  },
  // THETIS "I have forgotten my password / username"
  async forgotPassword(login: string): Promise<{ message: string; resetLink?: string | null }> {
    return ok(await fetch('/api/auth/forgot-password', jsonPost({ login })))
  },
  async forgotUsername(email: string): Promise<{ message: string; username?: string | null }> {
    return ok(await fetch('/api/auth/forgot-username', jsonPost({ email })))
  },
  async resetPassword(userId: string, token: string, password: string, retypePassword: string): Promise<{ message: string }> {
    return ok(await fetch('/api/auth/reset-password', jsonPost({ userId, token, password, retypePassword })))
  },
  // THETIS gemi sayfası › Data history
  async shipHistory(imo: string): Promise<{ events: { date: string; event: string; entity: string; detail: string }[] }> {
    return ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/history`, opts))
  },
  // Config › Companies (sunucuda) + belgeler
  async configCompanies(): Promise<{ canWrite: boolean; companies: Record<string, unknown>[] }> {
    return ok(await fetch('/api/config/companies', opts))
  },
  async createConfigCompany(c: Record<string, unknown>): Promise<Record<string, unknown>> {
    return ok(await fetch('/api/config/companies', jsonPost(c)))
  },
  async updateConfigCompany(ref: string, c: Record<string, unknown>): Promise<Record<string, unknown>> {
    return ok(await fetch(`/api/config/companies/${encodeURIComponent(ref)}`, { ...jsonPost(c), method: 'PUT' }))
  },
  async deleteConfigCompany(ref: string): Promise<void> {
    await ok(await fetch(`/api/config/companies/${encodeURIComponent(ref)}`, { ...opts, method: 'DELETE' }))
  },
  async importConfigCompanies(list: Record<string, unknown>[]): Promise<{ added: number }> {
    return ok(await fetch('/api/config/companies/import', jsonPost(list)))
  },
  async documents(ownerType: string, owner: string): Promise<{ documents: { id: string; name: string; at: string; by: string; size: number }[] }> {
    return ok(await fetch(`/api/documents?ownerType=${encodeURIComponent(ownerType)}&owner=${encodeURIComponent(owner)}`, opts))
  },
  async uploadDocument(ownerType: string, owner: string, file: File): Promise<void> {
    const f = new FormData(); f.append('ownerType', ownerType); f.append('owner', owner); f.append('file', file)
    await ok(await fetch('/api/documents', { ...opts, method: 'POST', body: f }))
  },
  async deleteDocument(id: string): Promise<void> {
    await ok(await fetch(`/api/documents/${encodeURIComponent(id)}`, { ...opts, method: 'DELETE' }))
  },
  async setShipNature(imo: string, scope: string, nature: string, companyName?: string): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/nature`, { ...jsonPost({ scope, nature, companyName }), method: 'PUT' }))
  },
  async registerShip(ship: { imo: string; name: string; shipType?: string; flag?: string; effectiveDate?: string; scopes?: string[]; nature?: string; companyName?: string }): Promise<void> {
    await ok(await fetch('/api/fleet/ships', jsonPost(ship)))
  },
  // Add ship: IMO ile ara → gemi bilgisi + önceki şirketin doğrulanmış kısmi raporları
  // Config > Users (THETIS): kurum kullanıcıları + "created user" ekleme
  async configUsers(): Promise<{ canManage: boolean; users: ConfigUser[]; availableFlags?: string[] | null }> {
    return ok<{ canManage: boolean; users: ConfigUser[]; availableFlags?: string[] | null }>(await fetch('/api/config/users', opts))
  },
  async addConfigUser(user: Record<string, unknown>): Promise<void> {
    await ok(await fetch('/api/config/users', jsonPost(user)))
  },
  // E2: kurum yöneticisi kullanıcıyı pasifleştirir / yeniden etkinleştirir (kayıt silinmez)
  async setConfigUserActive(id: string, active: boolean): Promise<void> {
    await ok(await fetch(`/api/config/users/${encodeURIComponent(id)}/${active ? 'reactivate' : 'deactivate'}`, jsonPost({})))
  },
  async updateConfigUser(id: string, user: Record<string, unknown>): Promise<void> {
    await ok(await fetch(`/api/config/users/${encodeURIComponent(id)}`, { ...jsonPost(user), method: 'PUT' }))
  },
  // Verifiers partnerships: şirket ister (Pending) → doğrulayıcı kabul/ret eder
  async partnerships(): Promise<Partnership[]> {
    return ok<Partnership[]>(await fetch('/api/partnerships', opts))
  },
  async partnership(id: string): Promise<Partnership> {
    return ok<Partnership>(await fetch(`/api/partnerships/${id}`, opts))
  },
  async setPartnershipObservation(id: string, observation: string): Promise<void> {
    await ok(await fetch(`/api/partnerships/${id}/observation`, { ...jsonPost({ observation }), method: 'PUT' }))
  },
  async requestPartnership(req: Record<string, unknown>): Promise<Partnership> {
    return ok<Partnership>(await fetch('/api/partnerships', jsonPost(req)))
  },
  async answerPartnership(id: string, accept: boolean, observation = ''): Promise<Partnership> {
    return ok<Partnership>(await fetch(`/api/partnerships/${id}/${accept ? 'accept' : 'reject'}`, jsonPost({ observation })))
  },
  // Doğrulayıcı: kurulmuş ortaklığı geri al (Revoke) / yeniden kur (Re-establish)
  async verifierPartnershipAction(id: string, action: 'revoke' | 'reestablish', observation = ''): Promise<Partnership> {
    return ok<Partnership>(await fetch(`/api/partnerships/${id}/${action}`, jsonPost({ observation })))
  },
  async cancelPartnership(id: string): Promise<void> {
    await ok(await fetch(`/api/partnerships/${id}`, { ...opts, method: 'DELETE' }))
  },
  async dismissPartnershipNotice(id: string): Promise<void> {
    await ok(await fetch(`/api/partnerships/${id}/dismiss`, jsonPost({})))
  },
  async lookupShip(imo: string): Promise<ShipLookup> {
    return ok<ShipLookup>(await fetch(`/api/fleet/ships/lookup/${encodeURIComponent(imo)}`, opts))
  },
  // THETIS kayıt akışı (Register → aktivasyon bağlantısı → kullanıcı adı + parola)
  async register(form: Record<string, unknown>): Promise<{ message: string; activationLink?: string | null }> {
    return ok<{ message: string; activationLink?: string | null }>(await fetch('/api/registration', jsonPost(form)))
  },
  async registrationActivation(token: string): Promise<{ name: string }> {
    return ok<{ name: string }>(await fetch(`/api/registration/activation/${encodeURIComponent(token)}`, opts))
  },
  async activateRegistration(token: string, username: string, password: string, retypePassword: string): Promise<{ message: string }> {
    return ok<{ message: string }>(await fetch('/api/registration/activate', jsonPost({ token, username, password, retypePassword })))
  },
  async releaseShip(imo: string, scope?: string): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/release`, jsonPost(scope ? { scope } : {})))
  },
  async assignVerifier(imo: string, verifierId: string, regime: Regime): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/assign-verifier`, jsonPost({ verifierId, regime })))
  },
  async unassignVerifier(imo: string, regime: Regime): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/unassign-verifier`, jsonPost({ regime })))
  },

  // Durumsuz emisyon hesabı (MRV/ETS/DCS) — rapor Böl.4
  async computeEmissions(
    fuels: (VoyageFuel & { date?: string; iceClass?: boolean })[],
    etsYear: number,
    iceClass: boolean,
    date?: string,
  ): Promise<EmissionResult> {
    return ok<EmissionResult>(await fetch('/api/emissions/compute', jsonPost({ fuels, etsYear, iceClass, date })))
  },
  /** Bir tarihte yürürlükteki kural sürümü ve değerleri (ekran katsayı tablosu tutmaz) */
  async ruleProfileInForce(regime: string, date?: string): Promise<RegimeProfileDetail> {
    const p = new URLSearchParams({ regime })
    if (date) p.set('date', date)
    return ok(await fetch(`/api/regime-profiles/in-force?${p}`, opts))
  },

  // Liman sözlüğü: koda ya da ada göre arama (en çok 30), ülkeler
  async ports(q: string, country?: string): Promise<{ ports: PortEntry[] }> {
    const p = new URLSearchParams({ q })
    if (country) p.set('country', country)
    return ok(await fetch(`/api/ports?${p}`, opts))
  },
  async voyageScope(departure: string, arrival: string): Promise<{ departure: PortEntry; arrival: PortEntry; category: string }> {
    return ok(await fetch(`/api/ports/scope?${new URLSearchParams({ departure, arrival })}`, opts))
  },
  async portCountries(): Promise<{ countries: PortCountry[] }> {
    return ok(await fetch('/api/ports/countries', opts))
  },

  // Sefer kaydet (ortak faaliyet kaydı) → değişmez 3-rejim hesap kaydı (YG-028/029/041/042)
  async recordVoyage(imo: string, body: VoyageInput): Promise<RecordVoyageResult> {
    return ok<RecordVoyageResult>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages`, jsonPost(body)),
    )
  },
  /** Sefer düzeltmesi: yeni veri sürümü ve yeniden hesap (önceki hesaplar güncel değil olarak kalır); gönderilmiş rapordaki sefer kilitli */
  async updateVoyage(imo: string, id: string, body: VoyageInput): Promise<RecordVoyageResult> {
    return ok<RecordVoyageResult>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages/${encodeURIComponent(id)}`, { ...jsonPost(body), method: 'PUT' }),
    )
  },
  // Geminin kayıtlı seferleri + kalıcı izlenebilir hesap kayıtları
  /** Tek liman (UN/LOCODE): ad, ülke, AEA, enlem / boylam — harita için */
  async port(locode: string): Promise<PortEntry> {
    return ok(await fetch(`/api/ports/${encodeURIComponent(locode)}`, opts))
  },
  async shipVoyages(imo: string): Promise<VoyagesResponse> {
    return ok<VoyagesResponse>(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages`, opts))
  },
  /** Tank ölçümleri ve ikmaller (from / to: yyyy-MM-dd) */
  async shipFuelStock(imo: string, from?: string, to?: string): Promise<FuelStockResponse> {
    const q = new URLSearchParams(); if (from) q.set('from', from); if (to) q.set('to', to)
    return ok<FuelStockResponse>(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/fuel-stock?${q}`, opts))
  },
  /** Geminin sefer / liman kalışı kayıtlarına bağlı rapor bulguları (ör. doğrulayıcının talebi) */
  async shipVoyageFindings(imo: string): Promise<{ findings: VoyageFinding[] }> {
    return ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyage-findings`, opts))
  },
  async voyageDrafts(): Promise<{ count: number; drafts: VoyageDraftItem[] }> {
    return ok(await fetch('/api/fleet/voyage-drafts', opts))
  },
  async voyageDraft(id: string): Promise<VoyageDraftItem> {
    return ok<VoyageDraftItem>(await fetch(`/api/fleet/voyage-drafts/${encodeURIComponent(id)}`, opts))
  },
  /** Bilinmeyen yakıt alanını vardiya dosyasından tamamlar */
  async completeDraftFieldFromFile(id: string, key: string, fileName: string, content: string): Promise<VoyageDraftItem> {
    return ok<VoyageDraftItem>(await fetch(`/api/fleet/voyage-drafts/${encodeURIComponent(id)}/fields/${encodeURIComponent(key)}/from-file`,
      jsonPost({ fileName, content })))
  },
  async approveVoyageDraft(id: string): Promise<VoyageDraftItem> {
    return ok<VoyageDraftItem>(await fetch(`/api/fleet/voyage-drafts/${encodeURIComponent(id)}/approve`, jsonPost({})))
  },

  async shipAnnualEmissions(imo: string): Promise<AnnualEmissionsResponse> {
    return ok<AnnualEmissionsResponse>(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/annual-emissions`, opts))
  },

  async previewAnnualEmissions(imo: string, period: AnnualEmissionPeriod): Promise<AnnualEmissionDetails> {
    return ok<AnnualEmissionDetails>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/annual-emissions/preview`, jsonPost(period)),
    )
  },

  async saveAnnualEmissions(imo: string, body: AnnualEmissionInput): Promise<AnnualEmissionDetails> {
    return ok<AnnualEmissionDetails>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/annual-emissions`, jsonPost(body)),
    )
  },
  async deleteAnnualEmissions(imo: string, id: string): Promise<void> {
    const response = await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/annual-emissions/${encodeURIComponent(id)}`, { ...opts, method: 'DELETE' })
    if (!response.ok) await ok(response)
  },
  // Sefer emisyonlarını TOPLU yükle (THETIS "Upload file of voyage emissions") — ; ayrılmış CSV metni
  async uploadVoyages(imo: string, csv: string, etsYear: number, iceClass: boolean, portOnly?: boolean): Promise<UploadResult> {
    return ok<UploadResult>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages/upload`, jsonPost({ csv, etsYear, iceClass, portOnly })),
    )
  },

  async deletePortEmissions(imo: string, ids: string[]): Promise<{ deleted: number }> {
    return ok<{ deleted: number }>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/port-emissions/delete`, jsonPost({ ids })),
    )
  },
  async deleteVoyageEmissions(imo: string, ids: string[]): Promise<{ deleted: number }> {
    return ok<{ deleted: number }>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyage-emissions/delete`, jsonPost({ ids })),
    )
  },

  // İzleme Planları (rol-süzülü liste; durum makinesi geçişleri)
  async monitoringPlans(): Promise<MpListResponse> {
    return ok<MpListResponse>(await fetch('/api/monitoring-plans', opts))
  },
  async monitoringPlan(id: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}`, opts))
  },
  async addPlanEquipment(id: string, equipment: MeasuringEquipmentInput): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/equipment`, jsonPost(equipment)))
  },
  async addPlanEmissionSource(id: string, source: ReportEmissionSourceInput): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/sources`, jsonPost(source)))
  },
  async updatePlanEquipment(id: string, rowId: string, equipment: MeasuringEquipmentInput): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/equipment/${encodeURIComponent(rowId)}`,
      { ...jsonPost(equipment), method: 'PUT' }))
  },
  async deletePlanEquipment(id: string, rowId: string): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/equipment/${encodeURIComponent(rowId)}`,
      { ...opts, method: 'DELETE' }))
  },
  async updatePlanEmissionSource(id: string, rowId: string, source: ReportEmissionSourceInput): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/sources/${encodeURIComponent(rowId)}`,
      { ...jsonPost(source), method: 'PUT' }))
  },
  async deletePlanEmissionSource(id: string, rowId: string): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/sources/${encodeURIComponent(rowId)}`,
      { ...opts, method: 'DELETE' }))
  },
  async createPlan(imo: string, regime: Regime, title?: string, cloneFromMrv = false): Promise<MpPlan> {
    return ok<MpPlan>(await fetch('/api/monitoring-plans', jsonPost({ imo, regime, title, cloneFromMrv })))
  },
  // action: submit | assess | request-revision | revise | submit-to-authority | revalidate | delete
  // generateVersion: onay penceresindeki "Generate MP document version" kutusu
  async planAction(id: string, action: string, note?: string, generateVersion = false): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/${action}`, jsonPost({ note, generateVersion })))
  },
  // THETIS C16: MP XML yükleme — submit=false yalnız doğrular, true ise planları dosyadakiyle değiştirir
  async uploadMpXml(body: { fileName: string, content: string, regime: Regime, submit: boolean }): Promise<{
    fileName: string, plans: number, shipsFound: number, shipsNotFound: number, errors: number, warnings: number,
    newReady: number, discarded: number, existingReady: number, submitted: boolean,
    uploaded: { imo: string, name: string }[],
    log: { level: string, imo: string | null, line: number | null, message: string }[] }> {
    return ok(await fetch('/api/monitoring-plans/xml', jsonPost(body)))
  },
  // THETIS Clone: seçilen bölümleri seçilen gemilerin planına yazar (versionId → o sürümün içeriği)
  async clonePlanTo(id: string, body: { imos: string[], sections: string[], generateVersion: boolean, versionId?: string | null }):
    Promise<{ cloned: { imo: string, name: string, planId: string }[], discarded: { imo: string, name: string | null, reason: string }[] }> {
    return ok(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/clone`, jsonPost(body)))
  },
  // MP revision: belge sürümleri + MP particulars
  async generateMpDocVersion(id: string, observations?: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/document-versions`, jsonPost({ observations })))
  },
  async editMpDocVersion(id: string, versionId: string, observations?: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/document-versions/${encodeURIComponent(versionId)}`,
      { ...jsonPost({ observations }), method: 'PUT' }))
  },
  async deleteMpDocVersion(id: string, versionId: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/document-versions/${encodeURIComponent(versionId)}`,
      { ...opts, method: 'DELETE' }))
  },
  async savePlanSection(id: string, key: string, value: unknown): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/sections/${encodeURIComponent(key)}`,
      { ...jsonPost(value), method: 'PUT' }))
  },
  async setPlanParticulars(id: string, creationDate: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/particulars`,
      { ...jsonPost({ creationDate }), method: 'PUT' }))
  },

  // Emisyon Raporları (S1–S14 durum makinesi)
  async emissionReports(): Promise<ErListResponse> {
    return ok<ErListResponse>(await fetch('/api/emission-reports', opts))
  },
  async emissionReport(id: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}`, opts))
  },
  async addReportEquipment(id: string, equipment: MeasuringEquipmentInput): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/equipment`, jsonPost(equipment)))
  },
  async updateReportEquipment(id: string, equipmentId: string, equipment: MeasuringEquipmentInput): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/equipment/${encodeURIComponent(equipmentId)}`,
      { ...jsonPost(equipment), method: 'PUT' }))
  },
  async deleteReportEquipment(id: string, equipmentId: string): Promise<MeasuringEquipmentUpdate> {
    return ok<MeasuringEquipmentUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/equipment/${encodeURIComponent(equipmentId)}`,
      { ...opts, method: 'DELETE' }))
  },
  async generateReportVersion(id: string, observations: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/versions`, jsonPost({ observations })))
  },
  async saveReportContent(id: string, content: Record<string, unknown>): Promise<{ content: Record<string, unknown> }> {
    return ok<{ content: Record<string, unknown> }>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/content`, { ...jsonPost(content), method: 'PUT' }))
  },
  async loadReportDataFromPlan(id: string): Promise<MonitoringPlanDataImport> {
    return ok<MonitoringPlanDataImport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/equipment/load-from-mp`, jsonPost({})))
  },
  async addReportEmissionSource(id: string, source: ReportEmissionSourceInput): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/sources`, jsonPost(source)))
  },
  async updateReportEmissionSource(id: string, sourceId: string, source: ReportEmissionSourceInput): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/sources/${encodeURIComponent(sourceId)}`,
      { ...jsonPost(source), method: 'PUT' }))
  },
  async deleteReportEmissionSource(id: string, sourceId: string): Promise<ReportEmissionSourceUpdate> {
    return ok<ReportEmissionSourceUpdate>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/sources/${encodeURIComponent(sourceId)}`,
      { ...opts, method: 'DELETE' }))
  },
  async createReport(imo: string, regime: Regime, period: number, fromAnnual?: boolean, partialFrom?: string, partialTo?: string): Promise<ErReport> {
    return ok<ErReport>(await fetch('/api/emission-reports', jsonPost({ imo, regime, period, fromAnnual, partialFrom, partialTo })))
  },
  async deleteReport(id: string): Promise<void> {
    const response = await fetch(`/api/emission-reports/${encodeURIComponent(id)}`, { ...opts, method: 'DELETE' })
    if (!response.ok) await ok(response)
  },
  // trigger: Gonder | DogrulamayaBasla | DuzeltmeIste | OlumsuzSonucla | Dogrula | YenidenDuzenle
  //          | IdareyeSun | EkBilgiIste | EkBilgiYanitla | KararOncesiDuzeltmeIste | IdariKararVer | KararSonrasiDuzelt
  /** B1: belge sürümünün / geçişin saklanan rapor içeriği. */
  /** Raporun güncel içeriği, sürüm belgesiyle aynı biçimde (resmî PDF çıktısı). */
  async reportCurrentDocument(id: string): Promise<Record<string, unknown>> {
    return ok(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/document`, opts))
  },
  async reportVersionSnapshot(id: string, eventId: string): Promise<Record<string, unknown>> {
    return ok(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/versions/${encodeURIComponent(eventId)}`, opts))
  },
  /** B25: raporun toplamını güncel veriden yeniden hesapla (yalnız Taslak / Düzeltme istendi). */
  async recalculateReport(id: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/recalculate`, jsonPost({})))
  },
  async reportTransition(id: string, trigger: string, note?: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/transition`, jsonPost({ trigger, note })))
  },
}

export interface GasResult { co2: number; ch4: number; n2o: number; co2e: number }
export interface RuleVersions { mrv: string; ets: string; dcs: string }
/** Sunucunun hesabı: faaliyet tarihinde yürürlükteki kural sürümünün değerleriyle (satır satır gaz kırılımı) */
export interface EmissionResult {
  mrv: number
  ets: number
  dcs: number
  lines: { mrv: GasResult; ets: GasResult; dcs: number; ruleVersions: RuleVersions }[]
  ruleVersions: RuleVersions
}

export const WORKSPACE_TR: Record<Workspace, string> = {
  Sirket: 'Şirket',
  Dogrulayici: 'Doğrulayıcı',
  YetkiliIdare: 'Yetkili İdare',
  SistemYonetimi: 'Sistem Yönetimi',
}

export interface AdminUser {
  id: string, userName: string, name: string | null, email: string | null, organization: string | null, organizationType: string,
  role: string, created: boolean, lastLogin: string | null, expiryDate: string | null, status: string, isMe: boolean, managedInFlagStates: boolean,
}
export interface BoardMessage {
  id: string, level: 'Info' | 'Warning' | 'Error', text: string, link: string | null, createdAt: string, dismissedAt: string | null, announcement: boolean,
}
