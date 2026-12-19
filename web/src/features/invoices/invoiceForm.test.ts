import { describe, expect, it } from "vitest";
import { parseAmount, toInvoiceRequest, toPartialPayment } from "./invoiceForm";

describe("parseAmount", () => {
  it("accepts the ways people type money", () => {
    expect(parseAmount("4850")).toBe(4850);
    expect(parseAmount("$4,850.50")).toBe(4850.5);
    expect(parseAmount(" 12.345 ")).toBe(12.35);
  });

  it("rejects anything else", () => {
    expect(parseAmount("")).toBeNull();
    expect(parseAmount("-5")).toBeNull();
    expect(parseAmount("abc")).toBeNull();
  });
});

describe("toInvoiceRequest", () => {
  it("builds a request with trimmed notes", () => {
    expect(toInvoiceRequest({ amount: "100", dueDate: "2027-01-15", notes: "  Net 30 " })).toEqual({
      ok: true,
      amount: 100,
      dueDate: "2027-01-15",
      notes: "Net 30",
    });
  });

  it("points at the field that is wrong", () => {
    expect(toInvoiceRequest({ amount: "x", dueDate: "2027-01-15", notes: "" })).toMatchObject({ field: "amount" });
    expect(toInvoiceRequest({ amount: "1", dueDate: "", notes: "" })).toMatchObject({ field: "dueDate" });
  });
});

describe("toPartialPayment", () => {
  it("accepts a running total below the amount", () => {
    expect(toPartialPayment("400", 1000, 0)).toEqual({ ok: true, amountPaid: 400 });
  });

  it("refuses full payment, zero and a lower total", () => {
    expect(toPartialPayment("1000", 1000, 0).ok).toBe(false);
    expect(toPartialPayment("0", 1000, 0).ok).toBe(false);
    expect(toPartialPayment("300", 1000, 400).ok).toBe(false);
  });
});
