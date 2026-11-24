// MRV-TR backend Web API istemcisi. Çerez tabanlı kimlik → credentials: 'include'.

export type Workspace = 'Sirket' | 'Dogrulayici' | 'YetkiliIdare' | 'SistemYonetimi'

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

const opts: RequestInit = { credentials: 'include' }

export const api = {
  async me(): Promise<Me | null> {
    const r = await fetch('/api/auth/me', opts)
    return r.ok ? ((await r.json()) as Me) : null
  },

  async login(username: string, password: string): Promise<Me> {
    const r = await fetch('/api/auth/login', {
      ...opts,
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, password }),
    })
    if (!r.ok) {
      const body = await r.json().catch(() => null)
      throw new Error(body?.message ?? 'Giriş başarısız')
    }
    return (await r.json()) as Me
  },

  async logout(): Promise<void> {
    await fetch('/api/auth/logout', { ...opts, method: 'POST' })
  },

  async ships(): Promise<ShipsResponse> {
    const r = await fetch('/api/ships', opts)
    if (!r.ok) throw new Error('HTTP ' + r.status)
    return (await r.json()) as ShipsResponse
  },
}

export const WORKSPACE_TR: Record<Workspace, string> = {
  Sirket: 'Şirket',
  Dogrulayici: 'Doğrulayıcı',
  YetkiliIdare: 'Yetkili İdare',
  SistemYonetimi: 'Sistem Yönetimi',
}
