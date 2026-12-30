// RDKit.js, on a thread of its own so that a long column does not freeze Excel's task pane.
//
//   --> {id: 7, fn: "MolLogP", args: ["c1ccccc1C"]}
//   <-- {id: 7, ok: true, value: 1.99502}
//   <-- {id: 7, ok: false, error: "..."}
//
// A function is named after the RDKit_ function of RDKit-Excel it agrees with. Arguments
// arrive checked and with their defaults filled in: functions.js does that.

importScripts("similarity.js");

// Where RDKit.js comes from: here, the folder setup.ps1 puts it in. publish.ps1 writes the
// address of the official package instead, and the hashes its files have to have.
const source = { address: "https://cdn.jsdelivr.net/npm/@rdkit/rdkit@2026.9.3/dist/", integrity: { "RDKit_minimal.js": "sha256-5romvk58FJNfrekh11dsuaT4F0GtdXXMPmlDW/kzDtg=", "RDKit_minimal.wasm": "sha256-ZINjlWSfFqoSRzQfDsay+rsCP9hvLmpwdEVZxHLjjfs=" } };

// The browser refuses a file that does not have the hash.
async function load(file, type) {
  const url = new URL(source.address + file, self.location.href);
  let response;
  try {
    response = await fetch(url, { integrity: source.integrity[file] ?? "" });
  } catch {
    throw new Error(`${file} could not be loaded from ${url.host}, or is not the file it should be.`);
  }
  if (!response.ok) throw new Error(`${file} could not be loaded from ${url.host}: ${response.status}`);
  return URL.createObjectURL(new Blob([await response.arrayBuffer()], { type }));
}

const loading = (async () => {
  const [script, wasm] = await Promise.all([
    load("RDKit_minimal.js", "text/javascript"),
    load("RDKit_minimal.wasm", "application/wasm"),
  ]);
  importScripts(script);
  const module = await initRDKitModule({ locateFile: () => wasm });
  URL.revokeObjectURL(script);
  URL.revokeObjectURL(wasm);
  return module;
})();
// Without RDKit.js this worker is of no use. Breaking it makes the next call start another,
// which tries again.
loading.catch(failure => setTimeout(() => { throw failure; }));
let rdkit;

// What RDKit.js calls a descriptor, by what the worksheet calls it.
const descriptorKeys = {
  Chi0n: "chi0n", Chi0v: "chi0v", Chi1n: "chi1n", Chi1v: "chi1v", Chi2n: "chi2n",
  Chi2v: "chi2v", Chi3n: "chi3n", Chi3v: "chi3v", Chi4n: "chi4n", Chi4v: "chi4v",
  Kappa1: "kappa1", Kappa2: "kappa2", Kappa3: "kappa3", Phi: "Phi",
  HallKierAlpha: "hallKierAlpha", LabuteASA: "labuteASA", TPSA: "tpsa",
  MolLogP: "CrippenClogP", MolMR: "CrippenMR", MolWt: "amw", ExactMolWt: "exactmw",
  FractionCSP3: "FractionCSP3", NumLipinskiHBA: "lipinskiHBA", NumLipinskiHBD: "lipinskiHBD",
  NumHBA: "NumHBA", NumHBD: "NumHBD", NumRotatableBonds: "NumRotatableBonds",
  NumHeavyAtoms: "NumHeavyAtoms", NumHeteroatoms: "NumHeteroatoms",
  NumAmideBonds: "NumAmideBonds", NumRings: "NumRings", NumAromaticRings: "NumAromaticRings",
  NumAliphaticRings: "NumAliphaticRings", NumSaturatedRings: "NumSaturatedRings",
  NumHeterocycles: "NumHeterocycles", NumAromaticHeterocycles: "NumAromaticHeterocycles",
  NumSaturatedHeterocycles: "NumSaturatedHeterocycles",
  NumAliphaticHeterocycles: "NumAliphaticHeterocycles", NumSpiroAtoms: "NumSpiroAtoms",
  NumBridgeheadAtoms: "NumBridgeheadAtoms", NumAtomStereoCenters: "NumAtomStereoCenters",
  NumUnspecifiedAtomStereoCenters: "NumUnspecifiedAtomStereoCenters",
};

// ----------------------------------------------------------------------
// Molecules live in WASM memory, which the garbage collector knows nothing about, so
// each of these frees what it made once use() is done with it.
// ----------------------------------------------------------------------

function shorten(text) {
  const oneLine = text.replace(/[\r\n]+/g, " ");
  return oneLine.length > 40 ? oneLine.slice(0, 40) + "..." : oneLine;
}

function using(thing, use) {
  try {
    return use(thing);
  } finally {
    thing.delete();
  }
}

function read(text) {
  if (text.startsWith("InChI=")) {
    throw new Error("RDKit.js writes InChI but cannot read it. Use SMILES or a MOL block.");
  }
  // As RDKit-Excel reads it. Left alone, RDKit.js keeps the hydrogens of a MOL block.
  const molecule = rdkit.get_mol(text, '{"removeHs":true}');
  if (!molecule) throw new Error(`Cannot read '${shorten(text)}' as a molecule.`);
  return molecule;
}

const withMolecule = (text, use) => using(read(text), use);

function withMatches(text, smarts, uniquify, use) {
  return withMolecule(text, molecule => {
    const query = rdkit.get_qmol(smarts);
    if (!query) throw new Error(`Cannot read '${shorten(smarts)}' as SMARTS.`);
    return using(query, q => {
      // No match is "{}" rather than an empty list.
      const found = JSON.parse(molecule.get_substruct_matches(q, JSON.stringify({ uniquify })));
      return use(Array.isArray(found) ? found : [], molecule);
    });
  });
}

// ----------------------------------------------------------------------
// Descriptors. RDKit.js works out all of them or none, and a sheet asks for several of
// the same molecule, so the last few thousand answers are kept.
// ----------------------------------------------------------------------

const DESCRIPTORS_KEPT = 5000;
const descriptorsOf = new Map();

function descriptors(text) {
  let answers = descriptorsOf.get(text);
  if (answers) {
    descriptorsOf.delete(text);
  } else {
    answers = withMolecule(text, m => JSON.parse(m.get_descriptors()));
    if (descriptorsOf.size >= DESCRIPTORS_KEPT) {
      descriptorsOf.delete(descriptorsOf.keys().next().value);
    }
  }
  descriptorsOf.set(text, answers);
  return answers;
}

// ----------------------------------------------------------------------
// The functions
// ----------------------------------------------------------------------

// The molecule in the notation it was written in, so a column of SMILES stays one.
const writeLike = (text, molecule) =>
  /[\r\n]/.test(text) ? molecule.get_molblock() : molecule.get_smiles();

// With no options at all RDKit.js takes deuterium away as well.
const removeHs = molecule => molecule.remove_hs_in_place("{}");

async function toBase64Png(canvas) {
  const blob = await canvas.convertToBlob({ type: "image/png" });
  const bytes = new Uint8Array(await blob.arrayBuffer());
  let binary = "";
  for (let i = 0; i < bytes.length; i += 0x8000) {
    binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  }
  return btoa(binary);
}

const functions = {
  version: () => rdkit.version(),

  async Structure(text, width, height, highlight) {
    const canvas = new OffscreenCanvas(width, height);
    const draw = (molecule, atoms, bonds) => {
      molecule.draw_to_canvas_with_highlights(canvas,
        JSON.stringify({ width, height, atoms, bonds }));
      return molecule.get_smiles();
    };
    const smiles = highlight === ""
      ? withMolecule(text, m => draw(m, [], []))
      : withMatches(text, highlight, true, (matches, m) =>
        draw(m, matches.flatMap(x => x.atoms), matches.flatMap(x => x.bonds)));
    return { png: await toBase64Png(canvas), smiles };
  },

  Smiles: (text, isomeric, kekule, rootedAtAtom, canonical, allBonds, allHs) =>
    withMolecule(text, m => {
      if (rootedAtAtom >= m.get_num_atoms()) {
        throw new Error(`The molecule has no atom ${rootedAtAtom}.`);
      }
      if (kekule) m.convert_to_kekule_form();
      return m.get_smiles(JSON.stringify({
        doIsomericSmiles: isomeric, doKekule: kekule, rootedAtAtom, canonical,
        allBondsExplicit: allBonds, allHsExplicit: allHs,
      }));
    }),
  CXSmiles: text => withMolecule(text, m => m.get_cxsmiles()),
  Smarts: (text, isomeric) =>
    withMolecule(text, m => m.get_smarts(JSON.stringify({ doIsomericSmiles: isomeric }))),
  InChI: (text, options) => withMolecule(text, m => m.get_inchi(options)),
  InchiKey: text => withMolecule(text, m => rdkit.get_inchikey_for_inchi(m.get_inchi())),
  MolBlock: text => withMolecule(text, m => m.get_molblock()),
  AddHs: text => withMolecule(text, m => (m.add_hs_in_place(), writeLike(text, m))),
  RemoveHs: text => withMolecule(text, m => (removeHs(m), writeLike(text, m))),

  // Not the descriptor RDKit.js calls NumAtoms, which counts the implicit hydrogens too.
  NumAtoms: text => withMolecule(text, m => m.get_num_atoms()),
  NumBonds: text => withMolecule(text, m => m.get_num_bonds()),

  HasSubstructMatch: (text, smarts) => withMatches(text, smarts, true, found => found.length > 0),
  CountSubstructMatches: (text, smarts, uniquify) =>
    withMatches(text, smarts, uniquify, found => found.length),

  MorganFingerprint: (text, radius, nBits) =>
    withMolecule(text, m => m.get_morgan_fp(JSON.stringify({ radius, nBits }))),
  RDKFingerprint: text => withMolecule(text, m => m.get_rdkit_fp()),
  PatternFingerprint: text => withMolecule(text, m => m.get_pattern_fp()),
  MACCSKeysFingerprint: text => withMolecule(text, m => m.get_maccs_fp()),
  HashedAtomPairFingerprint: text => withMolecule(text, m => m.get_atom_pair_fp()),
  HashedTopologicalTorsionFingerprint: text =>
    withMolecule(text, m => m.get_topological_torsion_fp()),

  RunReactionSmiles(smarts, reactants) {
    const reaction = rdkit.get_rxn(smarts);
    if (!reaction) throw new Error(`Cannot read '${shorten(smarts)}' as a reaction.`);
    return using(reaction, () => using(new rdkit.MolList(), list => {
      for (const smiles of reactants.split(".")) {
        withMolecule(smiles, m => {
          m.add_hs_in_place();
          list.append(m);
        });
      }
      let outcomes;
      try {
        outcomes = reaction.run_reactants(list, 1000);
      } catch {
        throw new Error(`The reaction does not take ${list.size()} reactants.`);
      }
      return using(outcomes, () => {
        if (outcomes.size() === 0) return null;
        return using(outcomes.get(0), products => {
          const smiles = [];
          for (let i = 0; i < products.size(); i++) {
            using(products.at(i), product => {
              removeHs(product);
              smiles.push(product.get_smiles());
            });
          }
          return smiles.join(".");
        });
      });
    }));
  },
};

for (const [name, key] of Object.entries(descriptorKeys)) {
  functions[name] = text => descriptors(text)[key];
}
for (const name of Object.keys(similarities)) {
  functions[name] = (first, second, a, b) => similarity(name, first, second, a, b);
}

function messageOf(failure) {
  return failure instanceof Error ? failure.message : "RDKit.js could not do this.";
}

self.onmessage = async ({ data: { id, fn, args } }) => {
  try {
    rdkit ??= await loading;
    const value = await functions[fn](...args);
    self.postMessage({ id, ok: true, value });
  } catch (failure) {
    self.postMessage({ id, ok: false, error: messageOf(failure) });
  }
};
