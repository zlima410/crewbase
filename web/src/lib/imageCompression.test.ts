import { describe, expect, it } from "vitest";
import { fitWithin } from "./imageCompression";

describe("fitWithin", () => {
  it("scales a 12 MP landscape photo down to 2048 on the long edge", () => {
    expect(fitWithin(4032, 3024)).toEqual({ width: 2048, height: 1536 });
  });

  it("scales portrait by height", () => {
    expect(fitWithin(3024, 4032)).toEqual({ width: 1536, height: 2048 });
  });

  it("never upscales a small image", () => {
    expect(fitWithin(800, 600)).toEqual({ width: 800, height: 600 });
  });
});
