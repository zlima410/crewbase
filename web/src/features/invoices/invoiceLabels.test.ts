import { describe, expect, it } from "vitest";
import { dueText, formatCalendarDate, invoiceBadgeState, invoiceStatusLabel } from "./invoiceLabels";

describe("invoiceBadgeState", () => {
  it("shows Overdue over the stored status", () => {
    expect(invoiceBadgeState("Sent", true)).toBe("Overdue");
    expect(invoiceBadgeState("Sent", false)).toBe("Sent");
  });

  it("labels part-paid in plain words", () => {
    expect(invoiceStatusLabel("PartiallyPaid")).toBe("Partially paid");
  });
});

describe("formatCalendarDate", () => {
  it("never shifts the day, whatever the browser zone", () => {
    expect(formatCalendarDate("2026-09-15")).toContain("15");
    expect(formatCalendarDate(null)).toBe("—");
  });
});

describe("dueText", () => {
  const today = "2026-12-19";

  it("counts days until the due date", () => {
    expect(dueText("Sent", "2026-12-19", today)).toBe("Due today");
    expect(dueText("Sent", "2026-12-20", today)).toBe("Due tomorrow");
    expect(dueText("Sent", "2027-01-18", today)).toBe("Due in 30 days");
  });

  it("counts days overdue for money still expected", () => {
    expect(dueText("Sent", "2026-12-18", today)).toBe("1 day overdue");
    expect(dueText("PartiallyPaid", "2026-12-07", today)).toBe("12 days overdue");
  });

  it("shows only the date once settled, or for a draft past its date", () => {
    expect(dueText("Paid", "2026-12-01", today)).toMatch(/^Due Dec 1/);
    expect(dueText("Draft", "2026-12-01", today)).toMatch(/^Due Dec 1/);
    expect(dueText("Sent", "2026-12-01", null)).toMatch(/^Due Dec 1/);
  });
});
