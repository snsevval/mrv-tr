export function startI18n(): void
export function t<T>(text: T): T
export function originalText(el: Node | null | undefined): string
export function currentLang(): 'tr' | 'en'
export function setLang(lang: string): void
export function sameText(original: string, typed: string): boolean
export function toOriginal(typed: string, list: string[]): string
export function tJoined(text: string): string | undefined
