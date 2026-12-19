import type { ScheduleItem } from "../../api/types";
import { addDays, daysCovered, type LocalDate } from "../../lib/zonedTime";

export type ScheduleEntry = {
  item: ScheduleItem;
  /** 1-based day of a multi-day job, e.g. day 2 of 3. */
  dayNumber: number;
  totalDays: number;
};

export type ScheduleDay = {
  date: LocalDate;
  entries: ScheduleEntry[];
};

export function weekDays(monday: LocalDate): LocalDate[] {
  return Array.from({ length: 7 }, (_, i) => addDays(monday, i));
}

/**
 * Puts each job under every company-local day it covers, so a three-day refinish
 * shows on all three. Within a day, jobs keep the API's start-time order.
 */
export function groupByDay(items: ScheduleItem[], days: LocalDate[], timeZone: string): ScheduleDay[] {
  const byDate = new Map<LocalDate, ScheduleEntry[]>(days.map((d) => [d, []]));

  for (const item of items) {
    const covered = daysCovered(item.scheduledStart, item.scheduledEnd, timeZone);
    covered.forEach((date, index) => {
      byDate.get(date)?.push({ item, dayNumber: index + 1, totalDays: covered.length });
    });
  }

  return days.map((date) => ({ date, entries: byDate.get(date)! }));
}
