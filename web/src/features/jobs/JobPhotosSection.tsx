import { useRef, useState } from "react";
import { toast } from "sonner";
import { Camera, ImageOff } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Input } from "../../components/ui/input";
import { Label } from "../../components/ui/label";
import { Skeleton } from "../../components/ui/skeleton";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "../../components/ui/dialog";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "../../components/ui/select";
import { useJobPhotos, useUploadJobPhoto } from "../../api/jobPhotos";
import type { JobPhoto, PhotoCategory } from "../../api/types";
import { prepareImage } from "../../lib/imageCompression";
import { formatInstant } from "../../lib/zonedTime";
import { PHOTO_CATEGORIES } from "./jobLabels";

type Props = { jobId: string; timeZone: string | null; canUpload: boolean };

/** Photos grouped by flooring stage, with a camera-first upload for phones. */
export function JobPhotosSection({ jobId, timeZone, canUpload }: Props) {
  const photos = useJobPhotos(jobId);
  const [viewing, setViewing] = useState<JobPhoto | null>(null);

  const groups = PHOTO_CATEGORIES.map((category) => ({
    category,
    items: (photos.data ?? []).filter((p) => p.category === category),
  })).filter((g) => g.items.length > 0);

  return (
    <div className="space-y-5">
      {canUpload && <PhotoUploader jobId={jobId} />}

      {photos.isLoading ? (
        <Skeleton className="h-32 w-full" />
      ) : photos.isError ? (
        <p className="text-destructive text-sm">Couldn't load photos.</p>
      ) : groups.length === 0 ? (
        <p className="text-muted-foreground text-sm">No photos yet.</p>
      ) : (
        groups.map((group) => (
          <section key={group.category} aria-label={`${group.category} photos`}>
            <h3 className="text-muted-foreground mb-2 text-xs font-semibold tracking-wide uppercase">
              {group.category} · {group.items.length}
            </h3>
            <ul className="grid grid-cols-3 gap-2 sm:grid-cols-4 lg:grid-cols-6">
              {group.items.map((photo) => (
                <li key={photo.id}>
                  <button
                    type="button"
                    onClick={() => setViewing(photo)}
                    className="bg-muted focus-visible:ring-ring/50 block aspect-square w-full overflow-hidden rounded-md focus-visible:ring-3 focus-visible:outline-none"
                    aria-label={photo.caption ?? `${photo.category} photo`}
                  >
                    {photo.url ? (
                      <img src={photo.url} alt="" loading="lazy" className="size-full object-cover" />
                    ) : (
                      <ImageOff className="text-muted-foreground m-auto size-6" aria-hidden />
                    )}
                  </button>
                </li>
              ))}
            </ul>
          </section>
        ))
      )}

      <Dialog open={viewing !== null} onOpenChange={(open) => !open && setViewing(null)}>
        <DialogContent className="max-w-3xl p-2 sm:p-4">
          <DialogTitle className="sr-only">{viewing?.category} photo</DialogTitle>
          {viewing?.url && (
            <img src={viewing.url} alt={viewing.caption ?? ""} className="max-h-[75vh] w-full rounded-md object-contain" />
          )}
          <DialogDescription className="px-1">
            <span className="text-foreground font-medium">{viewing?.category}</span>
            {viewing?.caption && <> · {viewing.caption}</>}
            <br />
            {viewing && `${viewing.uploadedByName} · ${formatInstant(viewing.createdAt, timeZone)}`}
          </DialogDescription>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function PhotoUploader({ jobId }: { jobId: string }) {
  const upload = useUploadJobPhoto(jobId);
  const fileInput = useRef<HTMLInputElement>(null);
  const [category, setCategory] = useState<PhotoCategory>("Before");
  const [caption, setCaption] = useState("");
  const [progress, setProgress] = useState<{ done: number; total: number; fraction: number } | null>(null);

  async function onFiles(files: FileList | null) {
    if (!files || files.length === 0) return;
    const list = Array.from(files);
    let failed = 0;

    for (const [index, file] of list.entries()) {
      setProgress({ done: index, total: list.length, fraction: 0 });
      try {
        const prepared = await prepareImage(file);
        await upload.mutateAsync({
          file: prepared.blob,
          contentType: prepared.contentType,
          category,
          caption: caption.trim(),
          onProgress: (fraction) => setProgress({ done: index, total: list.length, fraction }),
        });
      } catch (err) {
        failed++;
        toast.error(err instanceof Error ? err.message : `Couldn't upload ${file.name}`);
      }
    }

    setProgress(null);
    setCaption("");
    if (fileInput.current) fileInput.current.value = "";
    const ok = list.length - failed;
    if (ok > 0) toast.success(ok === 1 ? "Photo added" : `${ok} photos added`);
  }

  const busy = progress !== null;
  const percent = progress ? Math.round(((progress.done + progress.fraction) / progress.total) * 100) : 0;

  return (
    <div className="bg-muted/40 space-y-3 rounded-lg border border-dashed p-3">
      <div className="grid gap-3 sm:grid-cols-[12rem_1fr]">
        <div className="space-y-1.5">
          <Label htmlFor="photo-category">Stage</Label>
          <Select value={category} onValueChange={(v) => setCategory(v as PhotoCategory)} disabled={busy}>
            <SelectTrigger id="photo-category" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {PHOTO_CATEGORIES.map((c) => (
                <SelectItem key={c} value={c}>
                  {c}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="photo-caption">Caption (optional)</Label>
          <Input
            id="photo-caption"
            value={caption}
            maxLength={500}
            placeholder="e.g. Water damage by the dishwasher"
            onChange={(e) => setCaption(e.target.value)}
            disabled={busy}
          />
        </div>
      </div>

      <input
        ref={fileInput}
        type="file"
        accept="image/*"
        multiple
        className="sr-only"
        id="photo-file"
        onChange={(e) => void onFiles(e.target.files)}
        disabled={busy}
      />
      <Button
        type="button"
        size="lg"
        className="h-12 w-full text-base sm:w-auto"
        disabled={busy}
        onClick={() => fileInput.current?.click()}
      >
        <Camera className="size-5" aria-hidden />
        {busy ? `Uploading ${progress!.done + 1} of ${progress!.total}…` : "Add photos"}
      </Button>

      {busy && (
        <div
          className="bg-muted h-2 overflow-hidden rounded-full"
          role="progressbar"
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={percent}
          aria-label="Upload progress"
        >
          <div className="bg-primary h-full transition-[width]" style={{ width: `${percent}%` }} />
        </div>
      )}
    </div>
  );
}
