// Ön yüzdeki sabitlerin arka uçtakilerle birebir aynı kaldığını denetler.
// Arka uçtaki sözleşme dosyaları okunur; bir taraf değişip öbürü değişmezse test kırılır.
import enumsCs from '../../../../backend/src/Kroren.Api/Shared/Contract/Enums.cs?raw';
import errorCodesCs from '../../../../backend/src/Kroren.Api/Shared/Contract/ErrorCodes.cs?raw';
import hubEventsCs from '../../../../backend/src/Kroren.Api/Shared/Contract/HubEvents.cs?raw';
import * as Enums from './enums';
import { ErrorCodes } from './errorCodes';
import { HubEvents } from './hubEvents';

/** `public enum Ad { A, B, }` bloklarını { Ad: ['A', 'B'] } olarak çıkarır. */
function parseCsEnums(source: string): Record<string, string[]> {
  const result: Record<string, string[]> = {};
  for (const match of source.matchAll(/public enum (\w+)\s*\{([^}]*)\}/g)) {
    const body = match[2].replace(/\/\/\/.*$/gm, '');
    result[match[1]] = [...body.matchAll(/^\s*(\w+)\s*,?\s*$/gm)].map((m) => m[1]);
  }
  return result;
}

/** `class Ad { public const string X = "Y"; }` içindeki sabitleri { X: 'Y' } olarak çıkarır. */
function parseCsConstants(source: string, className: string): Record<string, string> {
  const block = source.match(new RegExp(`class ${className}\\s*\\{([\\s\\S]*?)\\n\\}`))?.[1] ?? '';
  return Object.fromEntries(
    [...block.matchAll(/public const string (\w+) = "([^"]+)";/g)].map((m) => [m[1], m[2]]),
  );
}

describe('Sözleşme · ön yüz sabitleri arka uçla aynı', () => {
  const csEnums = parseCsEnums(enumsCs);

  it('arka uçtaki bütün enum türleri ön yüzde de var', () => {
    // Verilen: arka uçtaki Enums.cs
    // Ne zaman: içindeki enum adları okununca
    // O zaman: her biri ön yüzde aynı adla tanımlı
    expect(Object.keys(csEnums).length).toBeGreaterThan(0);
    expect(Object.keys(csEnums).filter((name) => !(name in Enums))).toEqual([]);
  });

  it.each(Object.keys(parseCsEnums(enumsCs)))('%s değerleri aynı adlarla ve aynı sırada', (name) => {
    const frontend = (Enums as unknown as Record<string, Record<string, string>>)[name];
    expect(Object.keys(frontend)).toEqual(csEnums[name]);
    // Sunucu enum'u adıyla gönderir; değer de adla aynı olmalı.
    expect(Object.values(frontend)).toEqual(csEnums[name]);
  });

  it('hata kodları aynı', () => {
    expect(ErrorCodes).toEqual(parseCsConstants(errorCodesCs, 'ErrorCodes'));
  });

  it('SignalR olay adları aynı', () => {
    expect(HubEvents).toEqual(parseCsConstants(hubEventsCs, 'HubEvents'));
  });
});
