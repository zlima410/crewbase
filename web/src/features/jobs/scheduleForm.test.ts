import { describe, expect, it } from "vitest";
import { toFormValues, toScheduleRequest } from "./scheduleForm";

const CHICAGO = "America/Chicago";

describe("toScheduleRequest", () => {
  it("reads dates and times in the company's zone", () => {
    const result = toScheduleRequest(
      { startDate: "2026-01-13", startTime: "08:00", endDate: "2026-01-15", endTime: "17:00" },
      CHICAGO,
    );
    expect(result).toEqual({
      ok: true,
      request: { scheduledStart: "2026-01-13T14:00:00.000Z", scheduledEnd: "2026-01-15T23:00:00.000Z" },
    });
  });

  it("uses working-day defaults when times are blank", () => {
    const result = toScheduleRequest({ startDate: "2026-01-13", startTime: "", endDate: "2026-01-13", endTime: "" }, CHICAGO);
    expect(result).toEqual({
      ok: true,
      request: { scheduledStart: "2026-01-13T14:00:00.000Z", scheduledEnd: "2026-01-13T23:00:00.000Z" },
    });
  });

  it("allows a start with no end", () => {
    const result = toScheduleRequest({ startDate: "2026-01-13", startTime: "08:00", endDate: "", endTime: "17:00" }, CHICAGO);
    expect(result).toEqual({ ok: true, request: { scheduledStart: "2026-01-13T14:00:00.000Z", scheduledEnd: null } });
  });

  it("clears the schedule when both dates are blank", () => {
    const result = toScheduleRequest({ startDate: "", startTime: "08:00", endDate: "", endTime: "17:00" }, CHICAGO);
    expect(result).toEqual({ ok: true, request: { scheduledStart: null, scheduledEnd: null } });
  });

  it("rejects an end without a start", () => {
    const result = toScheduleRequest({ startDate: "", startTime: "08:00", endDate: "2026-01-13", endTime: "17:00" }, CHICAGO);
    expect(result).toMatchObject({ ok: false, field: "startDate" });
  });

  it("rejects an end before the start", () => {
    const result = toScheduleRequest(
      { startDate: "2026-01-14", startTime: "08:00", endDate: "2026-01-13", endTime: "17:00" },
      CHICAGO,
    );
    expect(result).toMatchObject({ ok: false, field: "endDate" });
  });
});

describe("toFormValues", () => {
  it("shows stored instants as company-local dates and times", () => {
    expect(toFormValues("2026-01-13T14:00:00Z", "2026-01-15T23:00:00Z", CHICAGO)).toEqual({
      startDate: "2026-01-13",
      startTime: "08:00",
      endDate: "2026-01-15",
      endTime: "17:00",
    });
  });

  it("starts blank with default times for an unscheduled job", () => {
    expect(toFormValues(null, null, CHICAGO)).toEqual({
      startDate: "",
      startTime: "08:00",
      endDate: "",
      endTime: "17:00",
    });
  });
});
