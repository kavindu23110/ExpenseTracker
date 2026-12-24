/** Shrinks a picture to fit a square of the given size. PNG keeps see-through parts; JPEG is smaller. */
export async function shrinkPicture(file: File, edge: number, type: "image/png" | "image/jpeg") {
  const bitmap = await createImageBitmap(file).catch(() => { throw new Error("That file could not be read as a picture. Choose a JPG, PNG or WEBP."); });
  const scale = Math.min(1, edge / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement("canvas");
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  const context = canvas.getContext("2d")!;
  if (type === "image/jpeg") {
    context.fillStyle = "#fff";
    context.fillRect(0, 0, canvas.width, canvas.height);
  }
  context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error("That picture could not be used."))), type, 0.9));
}
