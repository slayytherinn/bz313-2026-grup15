// Hangi rolün hangi ekran bölümüne girebileceği (docs/CONTRACT.md Bölüm 6).
// Asıl yetki denetimi sunucudadır (403 FORBIDDEN_ROLE); burası yalnızca kullanıcıya
// doğru ekranı göstermek içindir.

import { StaffRole } from '../../shared/contract';

export type StaffArea = 'kasa' | 'yonetim';

export const AREA_ROLES: Record<StaffArea, readonly StaffRole[]> = {
  // Garson kasa ekranını yalnızca görüntüler; düğmeler ilgili ekranlarda kapatılır.
  kasa: [StaffRole.Manager, StaffRole.Cashier, StaffRole.Waiter],
  yonetim: [StaffRole.Manager],
};

export const AREA_PATHS: Record<StaffArea, string> = {
  kasa: '/kasa',
  yonetim: '/yonetim',
};

/** Fiş programı (Printer) ekranlara giriş yapamaz. */
export function canUseScreens(role: StaffRole): boolean {
  return role !== StaffRole.Printer;
}

export function canAccess(area: StaffArea, role: StaffRole): boolean {
  return AREA_ROLES[area].includes(role);
}

/** Ödemeyi kasiyer ve yönetici alır; garson yalnızca görüntüler (Bölüm 6). */
export function canTakePayment(role: StaffRole): boolean {
  return role === StaffRole.Cashier || role === StaffRole.Manager;
}

/** Onay, ret, düzeltme ve iptali kasiyer ve yönetici yapar; garson yalnızca görüntüler (Bölüm 6). */
export function canManageOrders(role: StaffRole): boolean {
  return role === StaffRole.Cashier || role === StaffRole.Manager;
}

/** Masa aktarmayı kasiyer ve yönetici yapar (Bölüm 4, madde 27). */
export function canTransfer(role: StaffRole): boolean {
  return role === StaffRole.Cashier || role === StaffRole.Manager;
}

/** Girişten sonra açılan ekran: yönetici yönetime, diğerleri kasaya. */
export function homeArea(role: StaffRole): StaffArea {
  return role === StaffRole.Manager ? 'yonetim' : 'kasa';
}

/** Adresin hangi bölüme ait olduğu; bölüm dışıysa null. */
export function areaOfPath(pathname: string): StaffArea | null {
  for (const area of Object.keys(AREA_PATHS) as StaffArea[]) {
    const path = AREA_PATHS[area];
    if (pathname === path || pathname.startsWith(`${path}/`)) return area;
  }
  return null;
}
