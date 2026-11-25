// MRV-TR backend Web API istemcisi. Çerez tabanlı kimlik → credentials: 'include'.

export type Workspace = 'Sirket' | 'Dogrulayici' | 'YetkiliIdare' | 'SistemYonetimi'
export type Regime = 'Mrv' | 'Ets' | 'Dcs'

export interface Me {
  userId: string
  userName: string
  fullName?: string
  organizationId: string
  organizationName?: string
  workspace: Workspace
  orgRole: string
}

export interface Ship {
  id: string
  imo: string
  name: string
  shipType?: string
  flag?: string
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
}

export interface FleetResponse {
  count: number
  ships: FleetShip[]
}

export interface AuthorizedVerifier {
  id: string
  name: string
  regimes: Regime[]
}

// M3 — ortak faaliyet kaydı (sefer) + izlenebilir hesap
export interface VoyageFuel {
  fuelKey: string
  mass: number
  machine?: string
  category?: string
  redII?: boolean
}
export interface VoyageInput {
  departurePort?: string
  arrivalPort?: string
  departureDate: string
  arrivalDate: string
  departureTime?: string
  arrivalTime?: string
  distanceNm?: number
  seaHours?: number
  etsYear: number
  iceClass: boolean
  fuels: VoyageFuel[]
}
export interface RecordVoyageResult {
  id: string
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
  distanceNm: number | null
  fuels: { fuelKey: string; mass: number; category: string; machine: string }[]
  records: VoyageRecord[]
}
export interface VoyagesResponse {
  count: number
  voyages: VoyageItem[]
}

// M4 — İzleme Planı + durum makinesi (rapor Tablo 26)
export type MpStatus =
  | 'Taslak' | 'Dogrulayicida' | 'Degerlendirildi' | 'Revizyonda' | 'GuncelligiYitirdi' | 'IdareyeSunuldu'
export interface MpEvent {
  from: MpStatus
  to: MpStatus
  trigger: string
  actorOrgType: string
  actorOrgName?: string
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
}
export interface MpListResponse {
  count: number
  plans: MpPlan[]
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

async function ok<T>(r: Response): Promise<T> {
  if (!r.ok) {
    const b = await r.json().catch(() => null)
    throw new Error(b?.message ?? `HTTP ${r.status}`)
  }
  return (await r.json()) as T
}

export const api = {
  async me(): Promise<Me | null> {
    const r = await fetch('/api/auth/me', opts)
    return r.ok ? ((await r.json()) as Me) : null
  },
  async login(username: string, password: string): Promise<Me> {
    return ok<Me>(await fetch('/api/auth/login', jsonPost({ username, password })))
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
  async registerShip(ship: { imo: string; name: string; shipType?: string; flag?: string }): Promise<void> {
    await ok(await fetch('/api/fleet/ships', jsonPost(ship)))
  },
  async releaseShip(imo: string): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/release`, jsonPost({})))
  },
  async assignVerifier(imo: string, verifierId: string, regime: Regime): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/assign-verifier`, jsonPost({ verifierId, regime })))
  },
  async unassignVerifier(imo: string, regime: Regime): Promise<void> {
    await ok(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/unassign-verifier`, jsonPost({ regime })))
  },

  // Durumsuz emisyon hesabı (MRV/ETS/DCS) — rapor Böl.4
  async computeEmissions(
    fuels: VoyageFuel[],
    etsYear: number,
    iceClass: boolean,
  ): Promise<EmissionResult> {
    return ok<EmissionResult>(await fetch('/api/emissions/compute', jsonPost({ fuels, etsYear, iceClass })))
  },

  // Sefer kaydet (ortak faaliyet kaydı) → değişmez 3-rejim hesap kaydı (YG-028/029/041/042)
  async recordVoyage(imo: string, body: VoyageInput): Promise<RecordVoyageResult> {
    return ok<RecordVoyageResult>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages`, jsonPost(body)),
    )
  },
  // Geminin kayıtlı seferleri + kalıcı izlenebilir hesap kayıtları
  async shipVoyages(imo: string): Promise<VoyagesResponse> {
    return ok<VoyagesResponse>(await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages`, opts))
  },
  // Sefer emisyonlarını TOPLU yükle (THETIS "Upload file of voyage emissions") — ; ayrılmış CSV metni
  async uploadVoyages(imo: string, csv: string, etsYear: number, iceClass: boolean): Promise<UploadResult> {
    return ok<UploadResult>(
      await fetch(`/api/fleet/ships/${encodeURIComponent(imo)}/voyages/upload`, jsonPost({ csv, etsYear, iceClass })),
    )
  },

  // İzleme Planları (rol-süzülü liste; durum makinesi geçişleri)
  async monitoringPlans(): Promise<MpListResponse> {
    return ok<MpListResponse>(await fetch('/api/monitoring-plans', opts))
  },
  async monitoringPlan(id: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}`, opts))
  },
  async createPlan(imo: string, regime: Regime, title?: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch('/api/monitoring-plans', jsonPost({ imo, regime, title })))
  },
  // action: submit | assess | request-revision | revise | submit-to-authority
  async planAction(id: string, action: string, note?: string): Promise<MpPlan> {
    return ok<MpPlan>(await fetch(`/api/monitoring-plans/${encodeURIComponent(id)}/${action}`, jsonPost({ note })))
  },

  // Emisyon Raporları (S1–S14 durum makinesi)
  async emissionReports(): Promise<ErListResponse> {
    return ok<ErListResponse>(await fetch('/api/emission-reports', opts))
  },
  async emissionReport(id: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}`, opts))
  },
  async createReport(imo: string, regime: Regime, period: number): Promise<ErReport> {
    return ok<ErReport>(await fetch('/api/emission-reports', jsonPost({ imo, regime, period })))
  },
  // trigger: Gonder | DogrulamayaBasla | DuzeltmeIste | OlumsuzSonucla | Dogrula | YenidenDuzenle
  //          | IdareyeSun | EkBilgiIste | EkBilgiYanitla | KararOncesiDuzeltmeIste | IdariKararVer | KararSonrasiDuzelt
  async reportTransition(id: string, trigger: string, note?: string): Promise<ErReport> {
    return ok<ErReport>(await fetch(`/api/emission-reports/${encodeURIComponent(id)}/transition`, jsonPost({ trigger, note })))
  },
}

export interface EmissionResult {
  mrv: number
  ets: number
  dcs: number
}

export const WORKSPACE_TR: Record<Workspace, string> = {
  Sirket: 'Şirket',
  Dogrulayici: 'Doğrulayıcı',
  YetkiliIdare: 'Yetkili İdare',
  SistemYonetimi: 'Sistem Yönetimi',
}
