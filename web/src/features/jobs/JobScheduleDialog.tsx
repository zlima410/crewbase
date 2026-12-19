import { useState, type FormEvent } from "react";
import { toast } from "sonner";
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
import { useUpdateJobSchedule } from "../../api/jobs";
import type { Job } from "../../api/types";
import { toFormValues, toScheduleRequest, type ScheduleFormValues } from "./scheduleForm";

type Props = {
  job: Job;
  timeZone: string;
  open: boolean;
  onOpenChange: (open: boolean) => void;
};

export function JobScheduleDialog({ job, timeZone, open, onOpenChange }: Props) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>Schedule {job.jobNumber}</DialogTitle>
          <DialogDescription>
            Dates and times are in the company's time zone ({timeZone}).
          </DialogDescription>
        </DialogHeader>
        {/* Keyed so reopening starts from the saved values, not stale edits. */}
        {open && <ScheduleForm key={job.updatedAt} job={job} timeZone={timeZone} onDone={() => onOpenChange(false)} />}
      </DialogContent>
    </Dialog>
  );
}

function ScheduleForm({ job, timeZone, onDone }: { job: Job; timeZone: string; onDone: () => void }) {
  const update = useUpdateJobSchedule(job.id);
  const [values, setValues] = useState<ScheduleFormValues>(() =>
    toFormValues(job.scheduledStart, job.scheduledEnd, timeZone),
  );
  const [error, setError] = useState<{ field: "startDate" | "endDate"; message: string } | null>(null);
  const hasSchedule = job.scheduledStart !== null || job.scheduledEnd !== null;

  const set = (field: keyof ScheduleFormValues) => (e: React.ChangeEvent<HTMLInputElement>) => {
    setError(null);
    setValues((v) => ({ ...v, [field]: e.target.value }));
  };

  async function save(next: ScheduleFormValues, successMessage: string) {
    const result = toScheduleRequest(next, timeZone);
    if (!result.ok) {
      setError({ field: result.field, message: result.message });
      return;
    }
    try {
      await update.mutateAsync(result.request);
      toast.success(successMessage);
      onDone();
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Something went wrong");
    }
  }

  function onSubmit(e: FormEvent) {
    e.preventDefault();
    void save(values, "Schedule saved");
  }

  return (
    <form onSubmit={onSubmit} className="space-y-4" noValidate>
      <fieldset className="grid grid-cols-[1fr_8rem] gap-3">
        <legend className="mb-2 text-sm font-medium">Start</legend>
        <div className="space-y-1">
          <Label htmlFor="schedule-start-date" className="sr-only">Start date</Label>
          <Input
            id="schedule-start-date"
            type="date"
            value={values.startDate}
            onChange={set("startDate")}
            aria-invalid={error?.field === "startDate"}
          />
        </div>
        <div className="space-y-1">
          <Label htmlFor="schedule-start-time" className="sr-only">Start time</Label>
          <Input id="schedule-start-time" type="time" value={values.startTime} onChange={set("startTime")} />
        </div>
      </fieldset>

      <fieldset className="grid grid-cols-[1fr_8rem] gap-3">
        <legend className="mb-2 text-sm font-medium">End</legend>
        <div className="space-y-1">
          <Label htmlFor="schedule-end-date" className="sr-only">End date</Label>
          <Input
            id="schedule-end-date"
            type="date"
            value={values.endDate}
            min={values.startDate || undefined}
            onChange={set("endDate")}
            aria-invalid={error?.field === "endDate"}
          />
        </div>
        <div className="space-y-1">
          <Label htmlFor="schedule-end-time" className="sr-only">End time</Label>
          <Input id="schedule-end-time" type="time" value={values.endTime} onChange={set("endTime")} />
        </div>
      </fieldset>

      {error && (
        <p role="alert" className="text-destructive text-sm">
          {error.message}
        </p>
      )}

      <DialogFooter className="gap-2 sm:justify-between">
        {hasSchedule ? (
          <Button
            type="button"
            variant="ghost"
            disabled={update.isPending}
            onClick={() =>
              void save({ startDate: "", startTime: "", endDate: "", endTime: "" }, "Schedule cleared")
            }
          >
            Clear schedule
          </Button>
        ) : (
          <span />
        )}
        <div className="flex gap-2">
          <Button type="button" variant="outline" onClick={onDone}>
            Cancel
          </Button>
          <Button type="submit" disabled={update.isPending}>
            {update.isPending ? "Saving…" : "Save"}
          </Button>
        </div>
      </DialogFooter>
    </form>
  );
}
