# Ön yüz (C · Ön yüz)

Bu klasör ön yüz iş koluna (Roaa, Sude) aittir.

İlk iş: mevcut React demosunun (`kroren.zip`) buraya taşınması. Taşırken `node_modules/` ve `dist/` repoya eklenmez.
Demonun `docs/CONTRACT.md` ile uyuşmayan adları, sözleşmenin sonundaki "Ön yüz demosunun bu sözleşmeye uyarlanması" ekinde listelenmiştir.

Ortak sabitler (durumlar, roller, ödeme yöntemleri, SignalR olay adları) `src/shared/contract/` altında, arka uçtaki `Shared/Contract/` ile birebir aynı adlarla tutulur.

## Çalıştırma

Node.js 20 veya üstü gerekir.

    cd frontend
    npm install
    npm run dev        # http://localhost:5173 — /api ve /hubs, arka uca (localhost:5000) yönlenir
    npm run dev:mock   # arka uç olmadan, sahte API (src/mocks) ile çalışır
    npm test           # Vitest + React Testing Library
    npm run build      # tür denetimi ve üretim derlemesi

## Klasörler

- `src/app/`: sayfa yolları ve uygulama genelindeki metinler
- `src/features/<özellik>/`: her ekran kendi klasöründe; metinleri `i18n/{tr,en,zh}.json`
- `src/shared/api/`: API istemcisi, hata türleri, tutar/saat biçimleri
- `src/shared/realtime/`: SignalR bağlantısı (`/hubs/restaurant`)
- `src/shared/i18n/`: çoklu dil altyapısı (TR, EN, ZH; çeviri yoksa Türkçe)
- `src/shared/ui/`: tema (renkler, yazı tipleri). Renkler yalnızca `theme.css`'te tanımlanır.
- `src/mocks/`: sahte API ve `docs/CONTRACT.md` Bölüm 9'daki ortak deneme verisi
