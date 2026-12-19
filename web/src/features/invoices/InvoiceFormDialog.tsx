import { useState, type FormEvent } from "react";
import { toast } from "sonner";
import { Button } from "../../components/ui/button";
import { Input } from "../../components/ui/input";
import { Label } from "../../components/ui/label";
import { Textarea } from "../../components/ui/textarea";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "../../components/ui/dialog";
import { toInvoiceRequest, type InvoiceFormValues } from "./invoiceForm";

type Props = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description: string;
  submitLabel: string;
  initial: InvoiceFormValues;
  pending: boolean;
  onSubmit: (request: { amount: number; dueDate: string; notes: string | null }) => Promise<void>;
};

/** Shared by "Create invoice" on a job and "Edit" on an invoice. */
export function InvoiceFormDialog({ open, onOpenChange, ...props }: Props) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>{props.title}</DialogTitle>
          <DialogDescription>{props.description}</DialogDescription>
        </DialogHeader>
        {/* Mounted only while open so each opening starts from the saved values. */}
        {open && <InvoiceForm {...props} onCancel={() => onOpenChange(false)} />}
      </DialogContent>
    </Dialog>
  );
}

function InvoiceForm({
  initial,
  submitLabel,
  pending,
  onSubmit,
  onCancel,
}: Omit<Props, "open" | "onOpenChange" | "title" | "description"> & { onCancel: () => void }) {
  const [values, setValues] = useState(initial);
  const [error, setError] = useState<{ field: keyof InvoiceFormValues; message: string } | null>(null);

  const set =
    (field: keyof InvoiceFormValues) => (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
      setError(null);
      setValues((v) => ({ ...v, [field]: e.target.value }));
    };

  async function submit(e: FormEvent) {
    e.preventDefault();
    const result = toInvoiceRequest(values);
    if (!result.ok) {
      setError(result);
      return;
    }
    try {
      await onSubmit({ amount: result.amount, dueDate: result.dueDate, notes: result.notes });
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Something went wrong");
    }
  }

  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      <div className="grid grid-cols-2 gap-3">
        <div className="space-y-1.5">
          <Label htmlFor="invoice-amount">Amount</Label>
          <Input
            id="invoice-amount"
            inputMode="decimal"
            autoComplete="off"
            value={values.amount}
            onChange={set("amount")}
            aria-invalid={error?.field === "amount"}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="invoice-due">Due date</Label>
          <Input
            id="invoice-due"
            type="date"
            value={values.dueDate}
            onChange={set("dueDate")}
            aria-invalid={error?.field === "dueDate"}
          />
        </div>
      </div>
      <div className="space-y-1.5">
        <Label htmlFor="invoice-notes">Notes</Label>
        <Textarea
          id="invoice-notes"
          rows={3}
          maxLength={4000}
          placeholder="Payment terms, check number, anything the office should know"
          value={values.notes}
          onChange={set("notes")}
        />
      </div>

      {error && (
        <p role="alert" className="text-destructive text-sm">
          {error.message}
        </p>
      )}

      <DialogFooter className="gap-2">
        <Button type="button" variant="outline" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={pending}>
          {pending ? "Saving…" : submitLabel}
        </Button>
      </DialogFooter>
    </form>
  );
}
