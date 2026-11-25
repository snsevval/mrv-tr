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
    fuels: { fuelKey: string; mass: number; machine?: string; category?: string; redII?: boolean }[],
    etsYear: number,
    iceClass: boolean,
  ): Promise<EmissionResult> {
    return ok<EmissionResult>(await fetch('/api/emissions/compute', jsonPost({ fuels, etsYear, iceClass })))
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
