import type { UpdateJobScheduleRequest } from "../../api/types";
import { fromZoned, toZoned } from "../../lib/zonedTime";

export const DEFAULT_START_TIME = "08:00";
export const DEFAULT_END_TIME = "17:00";

/** What the dates form edits: company-local wall-clock values, blank when unset. */
export type ScheduleFormValues = {
  startDate: string;
  startTime: string;
  endDate: string;
  endTime: string;
};

export function toFormValues(
  scheduledStart: string | null,
  scheduledEnd: string | null,
  timeZone: string,
): ScheduleFormValues {
  const start = scheduledStart ? toZoned(scheduledStart, timeZone) : null;
  const end = scheduledEnd ? toZoned(scheduledEnd, timeZone) : null;
  return {
    startDate: start?.date ?? "",
    startTime: start?.time ?? DEFAULT_START_TIME,
    endDate: end?.date ?? "",
    endTime: end?.time ?? DEFAULT_END_TIME,
  };
}

export type ScheduleFormResult =
  | { ok: true; request: UpdateJobScheduleRequest }
  | { ok: false; field: "startDate" | "endDate"; message: string };

/**
 * Turns the form into UTC instants, reading each date and time in the company's
 * zone. A blank time falls back to the working-day default so picking dates alone
 * is enough.
 */
export function toScheduleRequest(values: ScheduleFormValues, timeZone: string): ScheduleFormResult {
  const { startDate, endDate } = values;
  const startTime = values.startTime || DEFAULT_START_TIME;
  const endTime = values.endTime || DEFAULT_END_TIME;

  if (!startDate && endDate) {
    return { ok: false, field: "startDate", message: "Pick a start date before an end date." };
  }

  const scheduledStart = startDate ? fromZoned(startDate, startTime, timeZone) : null;
  const scheduledEnd = endDate ? fromZoned(endDate, endTime, timeZone) : null;

  if (scheduledStart && scheduledEnd && scheduledEnd < scheduledStart) {
    return { ok: false, field: "endDate", message: "The end must not be before the start." };
  }

  return { ok: true, request: { scheduledStart, scheduledEnd } };
}
