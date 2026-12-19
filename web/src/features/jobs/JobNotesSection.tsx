import { useState, type FormEvent } from "react";
import { toast } from "sonner";
import { Button } from "../../components/ui/button";
import { Textarea } from "../../components/ui/textarea";
import { Skeleton } from "../../components/ui/skeleton";
import { useAddJobNote, useJobNotes } from "../../api/jobNotes";
import { formatInstant } from "../../lib/zonedTime";

const MAX_LENGTH = 2000;

function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]!.toUpperCase())
    .join("");
}

/** Append-only field notes, oldest first, like a job's logbook. */
export function JobNotesSection({ jobId, timeZone }: { jobId: string; timeZone: string | null }) {
  const notes = useJobNotes(jobId);
  const add = useAddJobNote(jobId);
  const [text, setText] = useState("");
  const trimmed = text.trim();

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    if (!trimmed) return;
    try {
      await add.mutateAsync(trimmed);
      setText("");
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Couldn't save the note");
    }
  }

  return (
    <div className="space-y-4">
      {notes.isLoading ? (
        <Skeleton className="h-16 w-full" />
      ) : notes.isError ? (
        <p className="text-destructive text-sm">Couldn't load notes.</p>
      ) : notes.data!.length === 0 ? (
        <p className="text-muted-foreground text-sm">No field notes yet. Notes can't be edited once added.</p>
      ) : (
        <ol className="space-y-4">
          {notes.data!.map((note) => (
            <li key={note.id} className="flex gap-3">
              <span
                aria-hidden
                className="bg-primary/10 text-primary flex size-8 shrink-0 items-center justify-center rounded-full text-xs font-semibold"
              >
                {initials(note.authorName)}
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm">
                  <span className="font-medium">{note.authorName}</span>{" "}
                  <span className="text-muted-foreground text-xs">{formatInstant(note.createdAt, timeZone)}</span>
                </p>
                <p className="mt-0.5 text-sm whitespace-pre-wrap break-words">{note.text}</p>
              </div>
            </li>
          ))}
        </ol>
      )}

      <form onSubmit={onSubmit} className="space-y-2">
        <label htmlFor="new-note" className="sr-only">
          Add a note
        </label>
        <Textarea
          id="new-note"
          placeholder="Add a note for the office or the next crew…"
          value={text}
          maxLength={MAX_LENGTH}
          onChange={(e) => setText(e.target.value)}
          className="min-h-20"
        />
        <div className="flex items-center justify-between gap-2">
          <span className="text-muted-foreground text-xs">
            {text.length > MAX_LENGTH - 200 ? `${MAX_LENGTH - text.length} characters left` : ""}
          </span>
          <Button type="submit" disabled={!trimmed || add.isPending} className="w-full sm:w-auto">
            {add.isPending ? "Adding…" : "Add note"}
          </Button>
        </div>
      </form>
    </div>
  );
}
