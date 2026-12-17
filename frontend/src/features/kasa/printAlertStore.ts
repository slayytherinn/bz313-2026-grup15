// Basılamayan fişler (H6 AC2; docs/CONTRACT.md Bölüm 7 ve 8.2). Fiş işinin numarası personele yalnızca
// PrintJobStatusChanged olayıyla gelir; sayfa yenilenince kaybolmasın diye sessionStorage'da tutulur.

import { useMemo, useSyncExternalStore } from 'react';
import { PrintJobStatus, type PrintJobStatusChangedPayload } from '../../shared/contract';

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
