import { describe, expect, it } from "vitest";
import type { ScheduleItem } from "../../api/types";
import { groupByDay, weekDays } from "./scheduleWeek";

const CHICAGO = "America/Chicago";

function item(id: string, start: string, end: string | null = null): ScheduleItem {
  return {
    id,
    jobNumber: id,
    status: "Scheduled",
    customerId: "c",
    customerName: "Sarah Johnson",
    propertyAddress: "123 Oak St",
    scheduledStart: start,
    scheduledEnd: end,
    workTypes: ["Refinishing"],
  };
}

describe("weekDays", () => {
  it("lists Monday to Sunday", () => {
    expect(weekDays("2026-01-12")).toEqual([
      "2026-01-12",
      "2026-01-13",
      "2026-01-14",
      "2026-01-15",
      "2026-01-16",
      "2026-01-17",
      "2026-01-18",
    ]);
  });
});

describe("groupByDay", () => {
  const days = weekDays("2026-01-12");

  it("places each job on its local day and keeps empty days", () => {
    const grouped = groupByDay(
      [item("mon", "2026-01-12T14:00:00Z"), item("tue", "2026-01-13T14:00:00Z")],
      days,
      CHICAGO,
    );

    expect(grouped).toHaveLength(7);
    expect(grouped[0].entries.map((e) => e.item.id)).toEqual(["mon"]);
    expect(grouped[1].entries.map((e) => e.item.id)).toEqual(["tue"]);
    expect(grouped[2].entries).toEqual([]);
  });

  it("repeats a multi-day job on every day it covers, with its day number", () => {
    const grouped = groupByDay([item("refinish", "2026-01-13T14:00:00Z", "2026-01-15T23:00:00Z")], days, CHICAGO);

    const hits = grouped.filter((d) => d.entries.length > 0);
    expect(hits.map((d) => d.date)).toEqual(["2026-01-13", "2026-01-14", "2026-01-15"]);
    expect(hits.map((d) => d.entries[0].dayNumber)).toEqual([1, 2, 3]);
    expect(hits[0].entries[0].totalDays).toBe(3);
  });

  it("shows only the in-week part of a job that started last week", () => {
    const grouped = groupByDay([item("long", "2026-01-08T14:00:00Z", "2026-01-13T23:00:00Z")], days, CHICAGO);

    const hits = grouped.filter((d) => d.entries.length > 0);
    expect(hits.map((d) => d.date)).toEqual(["2026-01-12", "2026-01-13"]);
    expect(hits[0].entries[0]).toMatchObject({ dayNumber: 5, totalDays: 6 });
  });

  it("buckets by the company's day, not UTC's", () => {
    // 23:30 Sunday in Chicago is Monday in UTC.
    const grouped = groupByDay([item("late", "2026-01-19T05:30:00Z")], days, CHICAGO);
    expect(grouped[6].entries.map((e) => e.item.id)).toEqual(["late"]);
  });
});
