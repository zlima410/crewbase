import { describe, expect, it } from "vitest";
import {
  addDays,
  daysCovered,
  fromZoned,
  isLocalDate,
  startOfWeek,
  todayIn,
  toZoned,
} from "./zonedTime";

const CHICAGO = "America/Chicago";

describe("toZoned / fromZoned", () => {
  it("converts winter times using CST", () => {
    expect(fromZoned("2026-01-13", "08:00", CHICAGO)).toBe("2026-01-13T14:00:00.000Z");
    expect(toZoned("2026-01-13T14:00:00.000Z", CHICAGO)).toEqual({ date: "2026-01-13", time: "08:00" });
  });

  it("converts summer times using CDT", () => {
    expect(fromZoned("2026-07-01", "08:00", CHICAGO)).toBe("2026-07-01T13:00:00.000Z");
  });

  it("round-trips across the spring-forward day", () => {
    expect(fromZoned("2026-03-08", "01:30", CHICAGO)).toBe("2026-03-08T07:30:00.000Z");
    expect(fromZoned("2026-03-08", "08:00", CHICAGO)).toBe("2026-03-08T13:00:00.000Z");
  });

  it("moves a time inside the spring-forward gap to just after it", () => {
    // 02:30 does not exist on 8 Mar 2026 in Chicago; the clock reads 03:30 CDT.
    expect(fromZoned("2026-03-08", "02:30", CHICAGO)).toBe("2026-03-08T08:30:00.000Z");
  });

  it("resolves an ambiguous fall-back time to a valid instant", () => {
    const iso = fromZoned("2026-11-01", "01:30", CHICAGO);
    expect(toZoned(iso, CHICAGO)).toEqual({ date: "2026-11-01", time: "01:30" });
  });

  it("does not depend on the browser's zone", () => {
    expect(toZoned("2026-01-13T05:30:00.000Z", CHICAGO).date).toBe("2026-01-12");
    expect(toZoned("2026-01-13T05:30:00.000Z", "Asia/Tokyo").date).toBe("2026-01-13");
  });
});

describe("calendar helpers", () => {
  it("adds days across month and year ends", () => {
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
  });

  it("finds the Monday of a week", () => {
    expect(startOfWeek("2026-01-12")).toBe("2026-01-12"); // Monday
    expect(startOfWeek("2026-01-18")).toBe("2026-01-12"); // Sunday
    expect(startOfWeek("2026-01-14")).toBe("2026-01-12");
  });

  it("validates plain dates", () => {
    expect(isLocalDate("2026-01-12")).toBe(true);
    expect(isLocalDate("2026-02-30")).toBe(false);
    expect(isLocalDate("12/01/2026")).toBe(false);
    expect(isLocalDate(null)).toBe(false);
  });

  it("gives today in the company's zone", () => {
    const now = new Date("2026-01-13T03:00:00.000Z"); // 9pm Jan 12 in Chicago
    expect(todayIn(CHICAGO, now)).toBe("2026-01-12");
  });
});

describe("daysCovered", () => {
  it("is one day for a job with no end", () => {
    expect(daysCovered("2026-01-13T14:00:00Z", null, CHICAGO)).toEqual(["2026-01-13"]);
  });

  it("lists every day of a multi-day job", () => {
    expect(daysCovered("2026-01-13T14:00:00Z", "2026-01-15T23:00:00Z", CHICAGO)).toEqual([
      "2026-01-13",
      "2026-01-14",
      "2026-01-15",
    ]);
  });

  it("does not spill onto the next day when ending at local midnight", () => {
    expect(daysCovered("2026-01-13T14:00:00Z", "2026-01-14T06:00:00Z", CHICAGO)).toEqual(["2026-01-13"]);
  });

  it("uses local days, not UTC days", () => {
    // 22:00 CST Monday to 23:00 CST Monday is Tuesday in UTC.
    expect(daysCovered("2026-01-13T04:00:00Z", "2026-01-13T05:00:00Z", CHICAGO)).toEqual(["2026-01-12"]);
  });
});
