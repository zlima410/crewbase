import { Link, useSearchParams } from "react-router-dom";
import { Button } from "../../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Skeleton } from "../../components/ui/skeleton";
import { useMe } from "../../api/me";
import { useSchedule } from "../../api/schedule";
import {
  addDays,
  formatDateRange,
  formatDayHeading,
  formatTime,
  isLocalDate,
  startOfWeek,
  todayIn,
} from "../../lib/zonedTime";
import { cn } from "../../lib/utils";
import { StatusBadge } from "../../components/common/StatusBadge";
import { statusAccent, workTypeLabel } from "../jobs/jobLabels";
import { groupByDay, weekDays, type ScheduleDay, type ScheduleEntry } from "./scheduleWeek";

export function SchedulePage() {
  const me = useMe();

  if (me.isLoading) return <Skeleton className="h-64 w-full" />;
  if (me.isError || !me.data) return <p className="text-destructive">Failed to load your account.</p>;

  if (!me.data.timeZoneId) {
    return (
      <Card>
        <CardHeader>
          <CardTitle>Schedule</CardTitle>
        </CardHeader>
        <CardContent>
          <p className="text-destructive">
            Your company has no time zone set, so the schedule can't be shown yet. Ask an owner to set one.
          </p>
        </CardContent>
      </Card>
    );
  }

  return <WeekSchedule timeZone={me.data.timeZoneId} />;
}

function WeekSchedule({ timeZone }: { timeZone: string }) {
  const [params, setParams] = useSearchParams();
  const today = todayIn(timeZone);
  const weekParam = params.get("week");
  const monday = startOfWeek(isLocalDate(weekParam) ? weekParam : today);
  const sunday = addDays(monday, 6);
  const isThisWeek = monday === startOfWeek(today);

  const { data, isLoading, isError, isFetching } = useSchedule(monday, sunday);
  const days = groupByDay(data?.items ?? [], weekDays(monday), timeZone);

  const goTo = (week: string | null) =>
    setParams((p) => {
      if (week) p.set("week", week);
      else p.delete("week");
      return p;
    });

  return (
    <div className="space-y-6">
      <Card>
        <CardHeader className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
          <div className="space-y-1">
            <CardTitle>Schedule</CardTitle>
            <p className="text-muted-foreground text-sm">
              {formatDateRange(monday, sunday)} · {timeZone}
            </p>
          </div>
          <div className="flex gap-2">
            <Button variant="outline" size="sm" onClick={() => goTo(addDays(monday, -7))}>
              Previous
            </Button>
            <Button variant="outline" size="sm" disabled={isThisWeek} onClick={() => goTo(null)}>
              This week
            </Button>
            <Button variant="outline" size="sm" onClick={() => goTo(addDays(monday, 7))}>
              Next
            </Button>
          </div>
        </CardHeader>
      </Card>

      {isLoading ? (
        <Skeleton className="h-64 w-full" />
      ) : isError ? (
        <p className="text-destructive">Failed to load the schedule.</p>
      ) : (
        <div className={cn("space-y-4", isFetching && "opacity-60")}>
          {days.map((day) => (
            <DaySection key={day.date} day={day} isToday={day.date === today} timeZone={timeZone} />
          ))}
        </div>
      )}
    </div>
  );
}

function DaySection({ day, isToday, timeZone }: { day: ScheduleDay; isToday: boolean; timeZone: string }) {
  return (
    <section aria-label={formatDayHeading(day.date)}>
      <h2 className={cn("mb-2 text-sm font-semibold uppercase tracking-wide", isToday ? "text-primary" : "text-muted-foreground")}>
        {formatDayHeading(day.date)}
        {isToday && <span className="ml-2 normal-case font-normal">(today)</span>}
      </h2>
      {day.entries.length === 0 ? (
        <p className="text-muted-foreground border-l-2 pl-3 text-sm">No jobs scheduled.</p>
      ) : (
        <ul className="space-y-2">
          {day.entries.map((entry) => (
            <EntryRow key={entry.item.id} entry={entry} timeZone={timeZone} />
          ))}
        </ul>
      )}
    </section>
  );
}

function EntryRow({ entry, timeZone }: { entry: ScheduleEntry; timeZone: string }) {
  const { item, dayNumber, totalDays } = entry;
  const work = item.workTypes.map(workTypeLabel).join(", ");

  return (
    <li>
      <Link
        to={`/jobs/${item.id}`}
        className={cn("bg-card hover:bg-muted/50 flex flex-col gap-1 rounded-md border border-l-4 p-3 transition-colors sm:flex-row sm:items-center sm:gap-4", statusAccent(item.status))}
      >
        <span className="text-muted-foreground w-40 shrink-0 text-sm">{timeText(entry, timeZone)}</span>
        <span className="min-w-0 flex-1">
          <span className="font-medium">
            {item.customerName}
            {work && ` — ${work}`}
          </span>
          <span className="text-muted-foreground block truncate text-sm">
            {item.jobNumber} · {item.propertyAddress}
          </span>
        </span>
        <span className="flex shrink-0 items-center gap-2">
          {totalDays > 1 && (
            <span className="text-muted-foreground text-xs">
              Day {dayNumber} of {totalDays}
            </span>
          )}
          <StatusBadge status={item.status} />
        </span>
      </Link>
    </li>
  );
}

function timeText({ item, dayNumber, totalDays }: ScheduleEntry, timeZone: string): string {
  const start = formatTime(item.scheduledStart, timeZone);
  const end = item.scheduledEnd ? formatTime(item.scheduledEnd, timeZone) : null;

  if (totalDays === 1) return end ? `${start} – ${end}` : start;
  if (dayNumber === 1) return `From ${start}`;
  if (dayNumber === totalDays) return end ? `Until ${end}` : "All day";
  return "All day";
}
