/**
 * Shrinks a phone photo before upload: a 12 MP iPhone shot (~3–5 MB, often HEIC)
 * becomes a ~2048px JPEG well under 1 MB, which matters on a job-site connection.
 * Falls back to the original file when the browser can't decode it or when
 * re-encoding wouldn't help.
 */
export const MAX_DIMENSION = 2048;
export const JPEG_QUALITY = 0.82;
export const ALLOWED_TYPES = ["image/jpeg", "image/png", "image/webp"] as const;

export type PreparedImage = { blob: Blob; contentType: string };

/** Target size that fits within maxDimension on the long edge, never upscaling. */
export function fitWithin(width: number, height: number, maxDimension = MAX_DIMENSION) {
  const scale = Math.min(1, maxDimension / Math.max(width, height));
  return { width: Math.round(width * scale), height: Math.round(height * scale) };
}

export async function prepareImage(file: File): Promise<PreparedImage> {
  const original = (ALLOWED_TYPES as readonly string[]).includes(file.type)
    ? { blob: file as Blob, contentType: file.type }
    : null;

  try {
    // imageOrientation honours EXIF rotation so portrait shots stay upright.
    const bitmap = await createImageBitmap(file, { imageOrientation: "from-image" });
    const { width, height } = fitWithin(bitmap.width, bitmap.height);

    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const ctx = canvas.getContext("2d");
    if (!ctx) throw new Error("no 2d context");
    ctx.drawImage(bitmap, 0, 0, width, height);
    bitmap.close();

    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, "image/jpeg", JPEG_QUALITY));
    if (!blob) throw new Error("encode failed");

    if (original && original.blob.size <= blob.size) return original;
    return { blob, contentType: "image/jpeg" };
  } catch {
    if (original) return original;
    throw new Error("This file type isn't supported. Use a JPEG, PNG or WebP photo.");
  }
}
