// Hangi rolün hangi ekrana girebileceği (docs/CONTRACT.md Bölüm 6).
// Asıl yetki denetimi sunucudadır (403 FORBIDDEN_ROLE); burası yalnızca kullanıcıya
// doğru ekranı göstermek içindir.

import { StaffRole } from '../../shared/contract';

/** Fiş programı (Printer) ekranlara giriş yapamaz. */
export function canUseScreens(role: StaffRole): boolean {
  return role !== StaffRole.Printer;
}
