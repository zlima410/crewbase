import { useState } from "react";
import { toast } from "sonner";
import { CheckCircle2, PauseCircle, PlayCircle, XCircle } from "lucide-react";
import { Button } from "../../components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "../../components/ui/dialog";
import { useUpdateJobStatus } from "../../api/jobs";
import type { Job, JobStatus } from "../../api/types";

type Action = {
  to: JobStatus;
  label: string;
  icon: typeof PlayCircle;
  variant: "default" | "outline" | "ghost";
  /** Final moves ask first, because they can't be undone from the app. */
  confirm?: { title: string; body: string; cta: string };
};

function actionFor(from: JobStatus, to: JobStatus): Action {
  switch (to) {
    case "InProgress":
      return {
        to,
        label: from === "Waiting" ? "Resume job" : "Start job",
        icon: PlayCircle,
        variant: "default",
      };
    case "Waiting":
      return { to, label: "Put on hold", icon: PauseCircle, variant: "outline" };
    case "Completed":
      return {
        to,
        label: "Complete job",
        icon: CheckCircle2,
        variant: "default",
        confirm: {
          title: "Mark this job complete?",
          body: "A completed job can't be reopened from the app. Add any final notes and After photos first.",
          cta: "Complete job",
        },
      };
    case "Cancelled":
      return {
        to,
        label: "Cancel job",
        icon: XCircle,
        variant: "ghost",
        confirm: {
          title: "Cancel this job?",
          body: "It will be taken off the schedule and can't be reopened from the app.",
          cta: "Cancel job",
        },
      };
    default:
      return { to, label: to, icon: PlayCircle, variant: "outline" };
  }
}

/**
 * The field workflow's main buttons. Only moves the server allows are offered, and
 * the primary action is full-width on a phone so it is easy to hit with a glove on.
 */
export function JobStatusActions({ job }: { job: Job }) {
  const update = useUpdateJobStatus(job.id);
  const [confirming, setConfirming] = useState<Action | null>(null);

  if (job.nextStatuses.length === 0) return null;

  const actions = job.nextStatuses.map((to) => actionFor(job.status, to));
  const primary = actions.filter((a) => a.variant === "default");
  const secondary = actions.filter((a) => a.variant !== "default");

  async function run(action: Action) {
    try {
      await update.mutateAsync(action.to);
      toast.success(
        action.to === "InProgress" ? "Job started" : action.to === "Completed" ? "Job completed" : "Status updated",
      );
      setConfirming(null);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Something went wrong");
    }
  }

  return (
    <>
      <div className="flex flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-center">
        {[...primary, ...secondary].map((action) => {
          const Icon = action.icon;
          return (
            <Button
              key={action.to}
              variant={action.variant}
              size="lg"
              className={action.variant === "default" ? "h-12 w-full text-base sm:w-auto" : "w-full sm:w-auto"}
              disabled={update.isPending}
              onClick={() => (action.confirm ? setConfirming(action) : void run(action))}
            >
              <Icon className="size-5" aria-hidden />
              {action.label}
            </Button>
          );
        })}
      </div>

      <Dialog open={confirming !== null} onOpenChange={(open) => !open && setConfirming(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{confirming?.confirm?.title}</DialogTitle>
            <DialogDescription>{confirming?.confirm?.body}</DialogDescription>
          </DialogHeader>
          <DialogFooter className="gap-2">
            <Button variant="outline" onClick={() => setConfirming(null)}>
              Not yet
            </Button>
            <Button
              variant={confirming?.to === "Cancelled" ? "destructive" : "default"}
              disabled={update.isPending}
              onClick={() => confirming && void run(confirming)}
            >
              {update.isPending ? "Saving…" : confirming?.confirm?.cta}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
