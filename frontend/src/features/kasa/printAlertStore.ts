// Basılamayan fişler (H6 AC2; docs/CONTRACT.md Bölüm 7 ve 8.2). Açılışta sunucudan yüklenir, sonra
// PrintJobStatusChanged olayıyla güncellenir. sessionStorage, yeniden gönderilip sonucu beklenenleri sayfa yenilenince korur.

import { useMemo, useSyncExternalStore } from 'react';
import { PrintJobStatus, type PrintJobStatusChangedPayload } from '../../shared/contract';
import { getFailedPrintJobs, getOrder } from './api';

const STORAGE_KEY = 'kroren.printAlerts';
const listeners = new Set<() => void>();

function read(): string {
  try {
    return sessionStorage.getItem(STORAGE_KEY) ?? '[]';
  } catch {
    return '[]'; // Depolama kapalı.
  }
}

function change(update: (jobs: PrintJobStatusChangedPayload[]) => PrintJobStatusChangedPayload[]): void {
  try {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(update(JSON.parse(read()))));
  } catch {
    // Depolama kapalı; uyarı tutulamaz.
  }
  listeners.forEach((listener) => listener());
}

/** Olayı işler: basılamayan fiş eklenir, basılan çıkar; yeniden gönderilen basılana kadar listede bekler. */
export function recordPrintJob(job: PrintJobStatusChangedPayload): void {
  change((jobs) => {
    const known = jobs.some(({ printJobId }) => printJobId === job.printJobId);
    if (!known) return job.status === PrintJobStatus.Failed ? [...jobs, job] : jobs;
    if (job.status === PrintJobStatus.Printed) return without(jobs, job.printJobId);
    return jobs.map((old) => (old.printJobId === job.printJobId ? job : old));
  });
}

/**
 * Basılamamış fişleri sunucudan alır. Listede olmayan eski uyarı kalkar; yeniden gönderilip sonucu beklenen,
 * bağlantı kopukken basılmadıysa kalır.
 * Yanıt beklenirken bir olay geldiyse yanıt eski olabilir, yeniden sorulur.
 */
export async function loadPrintAlerts(signal: AbortSignal): Promise<void> {
  let before: string;
  let failed: PrintJobStatusChangedPayload[];
  let waiting: PrintJobStatusChangedPayload[];
  do {
    before = read();
    failed = await getFailedPrintJobs(signal);
    waiting = await stillWaiting(JSON.parse(before), failed, signal);
    if (signal.aborted) return;
  } while (read() !== before);
  change(() => [...waiting, ...failed].sort((a, b) => a.printJobId - b.printJobId));
}

/** Sonucu beklenenlerden basılanları eler. Aktarma fişinin siparişi olmadığı için sonucu sorulamaz; uyarısı elle kapatılır. */
async function stillWaiting(
  jobs: PrintJobStatusChangedPayload[], failed: PrintJobStatusChangedPayload[], signal: AbortSignal,
): Promise<PrintJobStatusChangedPayload[]> {
  const waiting = jobs.filter((job) => job.status === PrintJobStatus.Pending
    && !failed.some(({ printJobId }) => printJobId === job.printJobId));
  const printed = await Promise.all(waiting.map(({ orderId }) => orderId !== null
    && getOrder(orderId, signal).then((order) => order.printStatus === PrintJobStatus.Printed, () => false)));
  return waiting.filter((_, index) => !printed[index]);
}

/** Yalnızca listede duran fişin durumu değişir: bu arada basılıp çıkan fiş geri gelmez. */
export function setPrintAlertStatus(printJobId: number, status: PrintJobStatus): void {
  change((jobs) => jobs.map((job) => (job.printJobId === printJobId ? { ...job, status } : job)));
}

export function removePrintAlert(printJobId: number): void {
  change((jobs) => without(jobs, printJobId));
}

export function usePrintAlerts(): PrintJobStatusChangedPayload[] {
  const stored = useSyncExternalStore(subscribe, read);
  return useMemo(() => JSON.parse(stored), [stored]);
}

function without(jobs: PrintJobStatusChangedPayload[], printJobId: number) {
  return jobs.filter((job) => job.printJobId !== printJobId);
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
