import { useSearchParams } from 'react-router-dom';
import { businessDay, isReportDay } from './day';

/** Adresteki gün; yoksa ya da geçersizse bugünün iş günü. */
export function useSelectedDay(): { day: string; isToday: boolean } {
  const [params] = useSearchParams();
  const today = businessDay(new Date());
  const asked = params.get('gun') ?? '';
  const day = isReportDay(asked, today) ? asked : today;
  return { day, isToday: day === today };
}
