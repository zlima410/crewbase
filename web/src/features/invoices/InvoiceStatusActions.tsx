import { useState, type FormEvent } from "react";
import { toast } from "sonner";
import { Ban, CheckCircle2, HandCoins, Send } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Input } from "../../components/ui/input";
import { Label } from "../../components/ui/label";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "../../components/ui/dialog";
import { useUpdateInvoiceStatus } from "../../api/invoices";
import type { Invoice, UpdateInvoiceStatusRequest } from "../../api/types";
import { formatMoney } from "./invoiceLabels";
import { toPartialPayment } from "./invoiceForm";

type Pending = "payment" | "paid" | "void" | null;

/**
 * Mark sent, record a payment, mark paid, or void. Only moves the API allows are
 * offered. Nothing here charges anyone (ADR-008); it records what already happened.
 */
export function InvoiceStatusActions({ invoice, today }: { invoice: Invoice; today: string | null }) {
  const update = useUpdateInvoiceStatus(invoice.id);
  const [open, setOpen] = useState<Pending>(null);
  const next = new Set(invoice.nextStatuses);

  if (next.size === 0) return null;

  async function run(body: UpdateInvoiceStatusRequest, message: string) {
    try {
      await update.mutateAsync(body);
      toast.success(message);
      setOpen(null);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Something went wrong");
    }
  }

  return (
    <>
      <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center">
        {next.has("Paid") && (
          <Button size="lg" className="h-12 w-full text-base sm:w-auto" disabled={update.isPending} onClick={() => setOpen("paid")}>
            <CheckCircle2 className="size-5" aria-hidden />
            Mark paid
          </Button>
        )}
        {next.has("Sent") && (
          <Button
            size="lg"
            variant="outline"
            className="w-full sm:w-auto"
            disabled={update.isPending}
            onClick={() => void run({ status: "Sent" }, "Marked as sent")}
          >
            <Send className="size-5" aria-hidden />
            Mark sent
          </Button>
        )}
        {next.has("PartiallyPaid") && (
          <Button
            size="lg"
            variant="outline"
            className="w-full sm:w-auto"
            disabled={update.isPending}
            onClick={() => setOpen("payment")}
          >
            <HandCoins className="size-5" aria-hidden />
            {invoice.status === "PartiallyPaid" ? "Update payment" : "Record partial payment"}
          </Button>
        )}
        {next.has("Void") && (
          <Button
            size="lg"
            variant="ghost"
            className="w-full sm:w-auto"
            disabled={update.isPending}
            onClick={() => setOpen("void")}
          >
            <Ban className="size-5" aria-hidden />
            Void
          </Button>
        )}
      </div>

      <Dialog open={open === "paid"} onOpenChange={(o) => !o && setOpen(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Mark {invoice.invoiceNumber} paid?</DialogTitle>
            <DialogDescription>
              Records {formatMoney(invoice.amount)} as received in full. A paid invoice can't be changed afterward.
            </DialogDescription>
          </DialogHeader>
          {open === "paid" && (
            <PaidForm
              defaultDate={today ?? ""}
              pending={update.isPending}
              onCancel={() => setOpen(null)}
              onSubmit={(paidDate) => run({ status: "Paid", paidDate: paidDate || null }, "Marked as paid")}
            />
          )}
        </DialogContent>
      </Dialog>

      <Dialog open={open === "payment"} onOpenChange={(o) => !o && setOpen(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Record a payment</DialogTitle>
            <DialogDescription>
              Enter the total received so far on this {formatMoney(invoice.amount)} invoice.
            </DialogDescription>
          </DialogHeader>
          {open === "payment" && (
            <PaymentForm
              invoice={invoice}
              pending={update.isPending}
              onCancel={() => setOpen(null)}
              onSubmit={(amountPaid) => run({ status: "PartiallyPaid", amountPaid }, "Payment recorded")}
            />
          )}
        </DialogContent>
      </Dialog>

      <Dialog open={open === "void"} onOpenChange={(o) => !o && setOpen(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Void {invoice.invoiceNumber}?</DialogTitle>
            <DialogDescription>
              A void invoice no longer counts as owed and can't be reopened. The job keeps this invoice number.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter className="gap-2">
            <Button variant="outline" onClick={() => setOpen(null)}>
              Keep it
            </Button>
            <Button
              variant="destructive"
              disabled={update.isPending}
              onClick={() => void run({ status: "Void" }, "Invoice voided")}
            >
              {update.isPending ? "Saving…" : "Void invoice"}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

function PaidForm({
  defaultDate,
  pending,
  onCancel,
  onSubmit,
}: {
  defaultDate: string;
  pending: boolean;
  onCancel: () => void;
  onSubmit: (paidDate: string) => Promise<void>;
}) {
  const [paidDate, setPaidDate] = useState(defaultDate);

  function submit(e: FormEvent) {
    e.preventDefault();
    void onSubmit(paidDate);
  }

  return (
    <form onSubmit={submit} className="space-y-4">
      <div className="space-y-1.5">
        <Label htmlFor="invoice-paid-date">Paid on</Label>
        <Input id="invoice-paid-date" type="date" value={paidDate} onChange={(e) => setPaidDate(e.target.value)} />
      </div>
      <DialogFooter className="gap-2">
        <Button type="button" variant="outline" onClick={onCancel}>
          Not yet
        </Button>
        <Button type="submit" disabled={pending}>
          {pending ? "Saving…" : "Mark paid"}
        </Button>
      </DialogFooter>
    </form>
  );
}

function PaymentForm({
  invoice,
  pending,
  onCancel,
  onSubmit,
}: {
  invoice: Invoice;
  pending: boolean;
  onCancel: () => void;
  onSubmit: (amountPaid: number) => Promise<void>;
}) {
  const [value, setValue] = useState(invoice.amountPaid > 0 ? String(invoice.amountPaid) : "");
  const [error, setError] = useState<string | null>(null);

  function submit(e: FormEvent) {
    e.preventDefault();
    const result = toPartialPayment(value, invoice.amount, invoice.amountPaid);
    if (!result.ok) {
      setError(result.message);
      return;
    }
    void onSubmit(result.amountPaid);
  }

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <div className="space-y-1.5">
        <Label htmlFor="invoice-amount-paid">Paid so far</Label>
        <Input
          id="invoice-amount-paid"
          inputMode="decimal"
          autoComplete="off"
          value={value}
          onChange={(e) => {
            setError(null);
            setValue(e.target.value);
          }}
          aria-invalid={error !== null}
        />
      </div>
      {error && (
        <p role="alert" className="text-destructive text-sm">
          {error}
        </p>
      )}
      <DialogFooter className="gap-2">
        <Button type="button" variant="outline" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={pending}>
          {pending ? "Saving…" : "Save payment"}
        </Button>
      </DialogFooter>
    </form>
  );
}
