// Yönetim menüsünün ve ana sayfasının simgeleri. Süstür; ekran okuyucu yalnızca bağlantının yazısını okur.

const PATHS = {
  categories: 'M4 5h16M4 12h16M4 19h10',
  tables: 'M3 9h18M5 9l-1 11M19 9l1 11M6 9V5h12v4',
  products: 'M3 17h18M4 17a8 8 0 0 1 16 0M12 9V6M10 6h4M3 20h18',
  staff: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21c0-4 3.5-6 8-6s8 2 8 6',
  daily: 'M4 20V4M4 20h16M8 16v-4M12 16V8M16 16v-6',
  cancellations: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM9 9l6 6M15 9l-6 6',
  kasa: 'M3 7h18v12H3zM3 11h18M7 15h4',
} as const;

export function AdminIcon({ name }: { name: keyof typeof PATHS }) {
  return (
    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={PATHS[name]} />
    </svg>
  );
}
