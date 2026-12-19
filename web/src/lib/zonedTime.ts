/**
 * Calendar math in the company's IANA time zone (ADR-012).
 *
 * The API stores and returns UTC instants. Everything the office sees, and every
 * "which day is this job on" decision, happens in the company's zone, never the
 * browser's: an owner checking the schedule while travelling must see the same days
 * as the crew. Plain dates are carried as "YYYY-MM-DD" strings so no Date object's
 * local zone can leak into them.
 */

export type LocalDate = string; // YYYY-MM-DD
export type LocalTime = string; // HH:mm

const partsFormatters = new Map<string, Intl.DateTimeFormat>();

function partsFormatter(timeZone: string): Intl.DateTimeFormat {
  let f = partsFormatters.get(timeZone);
  if (!f) {
    f = new Intl.DateTimeFormat("en-US", {
      timeZone,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      second: "2-digit",
      hourCycle: "h23",
    });
    partsFormatters.set(timeZone, f);
  }
  return f;
}

function wallClock(ms: number, timeZone: string) {
  const parts = Object.fromEntries(
    partsFormatter(timeZone)
      .formatToParts(new Date(ms))
      .filter((p) => p.type !== "literal")
      .map((p) => [p.type, Number(p.value)]),
  ) as Record<"year" | "month" | "day" | "hour" | "minute" | "second", number>;
  return parts;
}

function pad(n: number, width = 2): string {
  return String(n).padStart(width, "0");
}

/** The zone's UTC offset at an instant, in milliseconds (e.g. -6h for CST). */
function offsetAt(ms: number, timeZone: string): number {
  const w = wallClock(ms, timeZone);
  const asUtc = Date.UTC(w.year, w.month - 1, w.day, w.hour, w.minute, w.second);
  return asUtc - Math.floor(ms / 1000) * 1000;
}

/** The local date and time of a UTC instant in a zone. */
export function toZoned(iso: string, timeZone: string): { date: LocalDate; time: LocalTime } {
  const w = wallClock(new Date(iso).getTime(), timeZone);
  return {
    date: `${pad(w.year, 4)}-${pad(w.month)}-${pad(w.day)}`,
    time: `${pad(w.hour)}:${pad(w.minute)}`,
  };
}

/**
 * The UTC instant for a wall-clock time in a zone, as an ISO string. A time that
 * does not exist (inside a spring-forward gap) resolves to the instant just after
 * the gap, the way a clock that skipped ahead would read.
 */
export function fromZoned(date: LocalDate, time: LocalTime, timeZone: string): string {
  const [y, m, d] = date.split("-").map(Number);
  const [hh, mm] = time.split(":").map(Number);
  const wall = Date.UTC(y, m - 1, d, hh, mm);

  const first = wall - offsetAt(wall, timeZone);
  const second = wall - offsetAt(first, timeZone);
  return new Date(Math.max(first, second)).toISOString();
}

/** Today's date in a zone. */
export function todayIn(timeZone: string, now: Date = new Date()): LocalDate {
  return toZoned(now.toISOString(), timeZone).date;
}

function toUtcDate(date: LocalDate): Date {
  const [y, m, d] = date.split("-").map(Number);
  return new Date(Date.UTC(y, m - 1, d));
}

function fromUtcDate(d: Date): LocalDate {
  return `${pad(d.getUTCFullYear(), 4)}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}`;
}

export function addDays(date: LocalDate, days: number): LocalDate {
  const d = toUtcDate(date);
  d.setUTCDate(d.getUTCDate() + days);
  return fromUtcDate(d);
}

/** The Monday on or before a date. */
export function startOfWeek(date: LocalDate): LocalDate {
  const dow = toUtcDate(date).getUTCDay(); // 0 = Sunday
  return addDays(date, -((dow + 6) % 7));
}

export function isLocalDate(value: string | null | undefined): value is LocalDate {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  return fromUtcDate(toUtcDate(value)) === value;
}

/** Every local date from the job's start through its end. */
export function daysCovered(
  startIso: string,
  endIso: string | null,
  timeZone: string,
): LocalDate[] {
  const first = toZoned(startIso, timeZone).date;
  const startMs = new Date(startIso).getTime();
  const endMs = endIso ? new Date(endIso).getTime() : startMs;

  // End is exclusive: a job finishing at exactly midnight does not touch the next day.
  const last = endMs > startMs ? toZoned(new Date(endMs - 1).toISOString(), timeZone).date : first;

  const days: LocalDate[] = [];
  for (let d = first; d <= last; d = addDays(d, 1)) days.push(d);
  return days;
}

/** "Monday, Jan 12" for a plain date, independent of any zone. */
export function formatDayHeading(date: LocalDate): string {
  return toUtcDate(date).toLocaleDateString(undefined, {
    timeZone: "UTC",
    weekday: "long",
    month: "short",
    day: "numeric",
  });
}

/** "Jan 12 – Jan 18, 2026" for an inclusive date range. */
export function formatDateRange(from: LocalDate, to: LocalDate): string {
  const opts: Intl.DateTimeFormatOptions = { timeZone: "UTC", month: "short", day: "numeric" };
  const a = toUtcDate(from).toLocaleDateString(undefined, opts);
  const b = toUtcDate(to).toLocaleDateString(undefined, { ...opts, year: "numeric" });
  return `${a} – ${b}`;
}

/** An instant shown in the company's zone, e.g. "Tue, Jan 13, 8:00 AM". */
export function formatInstant(
  iso: string | null,
  timeZone: string | null | undefined,
  fallback = "Not set",
): string {
  if (!iso) return fallback;
  return new Date(iso).toLocaleString(undefined, {
    timeZone: timeZone ?? undefined,
    weekday: "short",
    month: "short",
    day: "numeric",
    year: "numeric",
    hour: "numeric",
    minute: "2-digit",
  });
}

/** Just the time of an instant in a zone, e.g. "8:00 AM". */
export function formatTime(iso: string, timeZone: string): string {
  return new Date(iso).toLocaleTimeString(undefined, {
    timeZone,
    hour: "numeric",
    minute: "2-digit",
  });
}
