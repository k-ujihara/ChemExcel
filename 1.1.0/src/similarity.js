// Similarities of two fingerprints written as '0' and '1'. RDKit.js has none, so these
// are RDKit's own definitions.
//
// x and y are the bits set in each, z those set in both, n the length.

const similarities = {
  TanimotoSimilarity: (x, y, z) => z / (x + y - z),
  DiceSimilarity: (x, y, z) => 2 * z / (x + y),
  CosineSimilarity: (x, y, z) => z / Math.sqrt(x * y),
  SokalSimilarity: (x, y, z) => z / (2 * x + 2 * y - 3 * z),
  RusselSimilarity: (x, y, z, n) => z / n,
  AllBitSimilarity: (x, y, z, n) => (n - (x + y - 2 * z)) / n,
  KulczynskiSimilarity: (x, y, z) => z * (x + y) / (2 * x * y),
  McConnaugheySimilarity: (x, y, z) => (z * (x + y) - x * y) / (x * y),
  AsymmetricSimilarity: (x, y, z) => z / Math.min(x, y),
  BraunBlanquetSimilarity: (x, y, z) => z / Math.max(x, y),
  OnBitSimilarity: (x, y, z) => z / (x + y - z),
  RogotGoldbergSimilarity(x, y, z, n) {
    const neither = n - x - y + z;
    return z === n ? 1 : z / (x + y) + neither / (2 * n - x - y);
  },
  TverskySimilarity: (x, y, z, n, a, b) => z / (a * x + b * y + (1 - a - b) * z),
};

function similarity(name, first, second, a, b) {
  if (!/^[01]+$/.test(first) || !/^[01]+$/.test(second)) {
    throw new Error("Both arguments must be fingerprints of '0' and '1'.");
  }
  if (first.length !== second.length) {
    throw new Error("The two fingerprints have different lengths.");
  }
  let x = 0, y = 0, z = 0;
  for (let i = 0; i < first.length; i++) {
    const inFirst = first[i] === "1", inSecond = second[i] === "1";
    if (inFirst) x++;
    if (inSecond) y++;
    if (inFirst && inSecond) z++;
  }
  // RDKit's answer when a fingerprint is empty, whatever the formula would make of it.
  if ((x === 0 || y === 0) && name !== "AllBitSimilarity") return 0;
  return similarities[name](x, y, z, first.length, a, b);
}
