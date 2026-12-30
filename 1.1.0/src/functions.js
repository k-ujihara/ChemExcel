// The worksheet functions: from what Excel passes to what the worker takes, and back.
// Excel learns their names and parameters from functions.json, which has to agree.

const Toolkit = (() => {
  const waiting = new Map();
  let worker = null;
  let lastId = 0;

  function start() {
    worker = new Worker("src/worker.js");
    worker.onmessage = ({ data }) => {
      const { resolve, reject } = waiting.get(data.id);
      waiting.delete(data.id);
      if (data.ok) resolve(data.value);
      else reject(new Error(data.error));
    };
    // The worker itself broke, so nothing it was asked will be answered. The next
    // call starts another.
    worker.onerror = event => {
      worker.terminate();
      worker = null;
      for (const { reject } of waiting.values()) {
        reject(new Error("RDKit.js stopped: " + event.message));
      }
      waiting.clear();
    };
  }

  return {
    call(fn, ...args) {
      if (!worker) start();
      return new Promise((resolve, reject) => {
        const id = ++lastId;
        waiting.set(id, { resolve, reject });
        worker.postMessage({ id, fn, args });
      });
    },
  };
})();

const invalid = message =>
  new CustomFunctions.Error(CustomFunctions.ErrorCode.invalidValue, message);

const notAvailable = message =>
  new CustomFunctions.Error(CustomFunctions.ErrorCode.notAvailable, message);

// ----------------------------------------------------------------------
// Arguments. One left out arrives as null.
// ----------------------------------------------------------------------

const isMissing = argument => argument === null || argument === undefined || argument === "";

// The text an argument stands for. A cell holding a structure arrives as an image object,
// and carries its SMILES in the alternative text.
function textOf(argument) {
  if (argument === null || typeof argument !== "object") return argument;
  return argument.type === "LocalImage" || argument.type === "WebImage"
    ? argument.altText
    : argument.basicValue;
}

function molecule(argument) {
  const text = textOf(argument);
  if (typeof text !== "string" || text.trim() === "") {
    throw invalid("A molecule is needed: SMILES, a MOL block, or a structure cell.");
  }
  return text;
}

const required = name => argument => {
  const text = textOf(argument);
  if (typeof text !== "string" || text === "") throw invalid(`${name} is needed, as text.`);
  return text;
};

const optionalText = argument => isMissing(argument) ? "" : String(argument);

const flag = fallback => argument => isMissing(argument) ? fallback : Boolean(argument);

const number = (name, fallback, least = -Infinity, most = Infinity) => argument => {
  if (isMissing(argument)) return fallback;
  if (typeof argument !== "number" || !(argument >= least && argument <= most)) {
    throw invalid(`${name} has to be a number from ${least} to ${most}.`);
  }
  return argument;
};

const integer = (...limits) => {
  const read = number(...limits);
  return argument => Math.trunc(read(argument));
};

// ----------------------------------------------------------------------
// Functions
// ----------------------------------------------------------------------

async function ask(name, ...args) {
  let value;
  try {
    value = await Toolkit.call(name, ...args);
  } catch (failure) {
    throw invalid(failure.message);
  }
  if (value === null || value === undefined || Number.isNaN(value)) {
    throw notAvailable("There is no answer for this molecule.");
  }
  return value;
}

// Offers the worker's function of this name, reading each argument with its reader.
function offer(name, readers, finish = value => value) {
  const call = async (...args) =>
    finish(await ask(name, ...readers.map((read, i) => read(args[i]))));
  CustomFunctions.associate(name.toUpperCase(), call);
  return call;
}

const structure = offer("Structure",
  [molecule, integer("width", 300, 16, 2000), integer("height", 200, 16, 2000), optionalText],
  ({ png, smiles }) => ({
    type: "LocalImage",
    image: { type: "PNG", data: png },
    altText: smiles,
  }));

offer("Smiles", [molecule, flag(true), flag(false), integer("rootedAtAtom", -1, -1),
  flag(true), flag(false), flag(false)]);
offer("Smarts", [molecule, flag(true)]);
offer("InChI", [molecule, optionalText]);
offer("HasSubstructMatch", [molecule, required("smarts")]);
offer("CountSubstructMatches", [molecule, required("smarts"), flag(true)]);
offer("MorganFingerprint",
  [molecule, integer("radius", 2, 0, 20), integer("nBits", 2048, 1, 32767)]);
offer("RunReactionSmiles", [required("reaction"), required("reactants")]);

for (const name of [
  "CXSmiles", "InchiKey", "MolBlock", "AddHs", "RemoveHs",
  "RDKFingerprint", "PatternFingerprint", "MACCSKeysFingerprint",
  "HashedAtomPairFingerprint", "HashedTopologicalTorsionFingerprint",
  "Chi0n", "Chi0v", "Chi1n", "Chi1v", "Chi2n", "Chi2v", "Chi3n", "Chi3v", "Chi4n", "Chi4v",
  "Kappa1", "Kappa2", "Kappa3", "Phi", "HallKierAlpha", "LabuteASA", "TPSA",
  "MolLogP", "MolMR", "MolWt", "ExactMolWt", "FractionCSP3",
  "NumLipinskiHBA", "NumLipinskiHBD", "NumHBA", "NumHBD", "NumRotatableBonds",
  "NumAtoms", "NumBonds", "NumHeavyAtoms", "NumHeteroatoms", "NumAmideBonds",
  "NumRings", "NumAromaticRings", "NumAliphaticRings", "NumSaturatedRings",
  "NumHeterocycles", "NumAromaticHeterocycles", "NumSaturatedHeterocycles",
  "NumAliphaticHeterocycles", "NumSpiroAtoms", "NumBridgeheadAtoms",
  "NumAtomStereoCenters", "NumUnspecifiedAtomStereoCenters",
]) {
  offer(name, [molecule]);
}

for (const name of [
  "TanimotoSimilarity", "DiceSimilarity", "CosineSimilarity", "SokalSimilarity",
  "RusselSimilarity", "AllBitSimilarity", "KulczynskiSimilarity", "McConnaugheySimilarity",
  "AsymmetricSimilarity", "BraunBlanquetSimilarity", "OnBitSimilarity",
  "RogotGoldbergSimilarity",
]) {
  offer(name, [required("fingerprint1"), required("fingerprint2")]);
}
offer("TverskySimilarity", [required("fingerprint1"), required("fingerprint2"),
  number("a", 0.5), number("b", 0.5)]);
