import { apiUrl } from '../../lib/apiUrl';

type Day = { date: string; count: number; level: number };
export type Activity = {
  username: string; waiting?: false; joined: string; today: string; synced: number; stale: boolean;
  stats: { total: number; thisYear: number; rolling: number; active: number; current: number;
    longest: number; best: Day | null; missing: number; asOf: string };
  start: string; end: string; days: Day[];
};
export async function activity(period: string, signal: AbortSignal): Promise<Activity | { username: string; waiting: true }> {
  const response = await fetch(apiUrl('/api/github/activity' +
    (period === 'rolling' ? '?period=365days' : period ? '?year=' + encodeURIComponent(period) : '')), { signal });
  if (!response.ok) throw new Error('Calendar unavailable');
  return response.json();
}

export function calendar(data: Activity) {
  const start = Date.parse(data.start);
  const offset = new Date(start).getUTCDay();
  const days = new Map(data.days.map(day => [day.date, day]));
  return Array.from({ length: (Date.parse(data.end) - start) / 86400000 + 1 }, (_, index) => {
    const day = new Date(start + index * 86400000);
    const date = day.toISOString().slice(0, 10);
    const record = days.get(date);
    return {
      date, column: Math.floor((index + offset) / 7) + 2, row: day.getUTCDay() + 2,
      month: day.getUTCDate() === 1 ? day.toLocaleString('en', { timeZone: 'UTC', month: 'short' }) : '',
      level: record?.level, label: date + ' · ' + (record ? record.count + (record.count === 1 ? ' contribution' : ' contributions')
        : date < data.joined ? 'Before account creation' : 'Data unavailable')
    };
  });
}
