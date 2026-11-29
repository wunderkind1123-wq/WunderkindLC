// «📱 Panel» parolsiz kirishi o'zi ishga tushsinmi. «Chiqish»dan keyin shu Mini App ochilishida O'CHADI (aks holda
// foydalanuvchi chiqib ham, profil almashtirib ham bo'lmasdi); ilova qayta ochilganda sessionStorage yangi bo'ladi.

const KEY = 'tg-autologin-off'

export function telegramAutoLoginEnabled(): boolean {
  try {
    return !sessionStorage.getItem(KEY)
  } catch {
    return true // storage bloklangan — odatiy holat
  }
}

export function setTelegramAutoLogin(enabled: boolean): void {
  try {
    if (enabled) sessionStorage.removeItem(KEY)
    else sessionStorage.setItem(KEY, '1')
  } catch {
    // storage bloklangan — e'tiborsiz
  }
}
