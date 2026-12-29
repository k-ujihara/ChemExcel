const benzeneBlock = `
     test

  6  6  0  0  0  0  0  0  0  0999 V2000
    1.5000    0.0000    0.0000 C   0  0
    0.7500   -1.2990    0.0000 C   0  0
   -0.7500   -1.2990    0.0000 C   0  0
   -1.5000    0.0000    0.0000 C   0  0
   -0.7500    1.2990    0.0000 C   0  0
    0.7500    1.2990    0.0000 C   0  0
  1  2  2  0
  2  3  1  0
  3  4  2  0
  4  5  1  0
  5  6  2  0
  6  1  1  0
M  END
`;

const tests = {};

function equal(actual, expected) {
  if (actual !== expected) throw new Error(`expected ${expected}, got ${actual}`);
}

async function refused(call) {
  let answer;
  try {
    answer = await call();
  } catch (failure) {
    equal(failure.code, "#VALUE!");
    return failure.message;
  }
  throw new Error(`expected a refusal, got ${JSON.stringify(answer).slice(0, 80)}`);
}

async function pictureOf(cell) {
  const picture = new Image();
  picture.src = `data:image/png;base64,${cell.image.data}`;
  await picture.decode();
  document.getElementById("pictures").append(picture);
  const canvas = new OffscreenCanvas(picture.width, picture.height);
  const context = canvas.getContext("2d");
  context.drawImage(picture, 0, 0);
  const { data } = context.getImageData(0, 0, picture.width, picture.height);
  let dark = 0;
  for (let i = 0; i < data.length; i += 4) {
    if (data[i + 3] > 128 && data[i] + data[i + 1] + data[i + 2] < 300) dark++;
  }
  return { width: picture.width, height: picture.height, dark };
}

tests["every function in functions.json is associated, and no other"] = async () => {
  const { functions } = await (await fetch("functions.json")).json();
  equal(Object.keys(registered).sort().join(), functions.map(f => f.id).sort().join());
};

async function sha256(text) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text));
  return [...new Uint8Array(digest)].map(b => b.toString(16).padStart(2, "0")).join("");
}

// What is wrong with the answer to one line of expected.json, or null.
async function disagreement({ fn, args, value, sha256: hash, refused }) {
  let answer;
  try {
    answer = await registered[fn](...args);
  } catch (failure) {
    if (refused) return failure.code === "#VALUE!" ? null : `${failure.code}, not #VALUE!`;
    if (value === null) return failure.code === "#N/A" ? null : `${failure.code}, not #N/A`;
    return `expected ${JSON.stringify(value ?? hash)}, got ${failure.code} ${failure.message}`;
  }
  if (refused) return `expected a refusal, got ${JSON.stringify(answer)}`;
  if (hash) return await sha256(answer) === hash ? null : "another fingerprint";
  const same = typeof value === "number" && typeof answer === "number"
    ? Math.abs(answer - value) <= 1e-9 * Math.max(1, Math.abs(value))
    : answer === value;
  return same ? null : `expected ${JSON.stringify(value)}, got ${JSON.stringify(answer)}`;
}

// expected.json is what RDKit-Excel answers; expect.py writes it.
tests["every function agrees with RDKit-Excel"] = async () => {
  const cases = await (await fetch("checks/expected.json")).json();
  const asked = new Set(cases.map(c => c.fn));
  const missing = Object.keys(registered).filter(id => id !== "STRUCTURE" && !asked.has(id));
  equal(missing.join(), "");
  const wrong = [];
  await Promise.all(cases.map(async c => {
    const problem = await disagreement(c);
    if (problem) wrong.push(`${c.fn}: ${problem}, for ${JSON.stringify(c.args).slice(1, -1)}`);
  }));
  if (wrong.length) {
    throw new Error(`${wrong.length} of ${cases.length} differ\n${wrong.sort().join("\n")}`);
  }
  document.getElementById("compared").textContent = `${cases.length} answers compared`;
};

tests["MOLLOGP reads a MOL block"] = async () =>
  equal(await registered.MOLLOGP(benzeneBlock), await registered.MOLLOGP("c1ccccc1"));

tests["ADDHS gives the hydrogens of a MOL block places, and keeps the stereochemistry"] = async () => {
  for (const smiles of ["C[C@H](N)C(=O)O", "C[C@@H](N)C(=O)O", "CN1CCC[C@H]1c1cccnc1"]) {
    const block = await registered.ADDHS(await registered.MOLBLOCK(smiles));
    equal(await registered.SMILES(block), await registered.SMILES(smiles));
    const places = block.split("\n").filter(line => / H  /.test(line)).map(line => line.slice(0, 30));
    if (places.length < 7) throw new Error(`only ${places.length} hydrogens`);
    equal(new Set(places).size, places.length);
  }
};

tests["STRUCTURE is a LocalImage of the default size, with something drawn"] = async () => {
  const cell = await registered.STRUCTURE("CC(C)Cc1ccc(cc1)C(C)C(=O)O");
  equal(cell.type, "LocalImage");
  equal(cell.image.type, "PNG");
  equal(cell.altText, "CC(C)Cc1ccc(C(C)C(=O)O)cc1");
  const { width, height, dark } = await pictureOf(cell);
  equal(`${width}x${height}`, "300x200");
  if (dark < 100) throw new Error(`only ${dark} dark pixels`);
};

tests["STRUCTURE takes a size"] = async () => {
  // Excel passes null for an argument left out.
  const { width, height } = await pictureOf(await registered.STRUCTURE("c1ccccc1", 120, null));
  equal(`${width}x${height}`, "120x200");
};

tests["STRUCTURE highlights a substructure, and draws without one that is absent"] = async () => {
  const plain = await registered.STRUCTURE("c1ccccc1CO");
  const highlighted = await registered.STRUCTURE("c1ccccc1CO", null, null, "[OH]");
  const absent = await registered.STRUCTURE("c1ccccc1CO", null, null, "N");
  await pictureOf(highlighted);
  if (highlighted.image.data === plain.image.data) throw new Error("nothing was highlighted");
  equal(absent.image.data, plain.image.data);
  await refused(() => registered.STRUCTURE("c1ccccc1CO", null, null, "c1cc("));
};

tests["a structure cell stands for its molecule"] = async () => {
  const cell = await registered.STRUCTURE("c1ccccc1C");
  equal(await registered.MOLLOGP(cell), await registered.MOLLOGP("c1ccccc1C"));
};

tests["what is not a molecule is refused"] = async () => {
  equal(await refused(() => registered.MOLLOGP("c1ccc")), "Cannot read 'c1ccc' as a molecule.");
  equal(await refused(() => registered.MOLLOGP("InChI=1S/CH4/h1H4")),
    "RDKit.js writes InChI but cannot read it. Use SMILES or a MOL block.");
  for (const nothing of ["", null, 0, true, { type: "LocalImage" }]) {
    await refused(() => registered.MOLLOGP(nothing));
  }
  await refused(() => registered.STRUCTURE("c1ccccc1", 5));
};

tests["a column of 500 is answered in order"] = async () => {
  const column = Array.from({ length: 500 }, (_, i) => "C".repeat(1 + i % 25));
  const answers = await Promise.all(column.map(text => registered.MOLLOGP(text)));
  for (let i = 25; i < 500; i++) equal(answers[i], answers[i % 25]);
  if (new Set(answers).size !== 25) throw new Error("answers were mixed up");
};

(async () => {
  let failed = 0;
  for (const [name, test] of Object.entries(tests)) {
    const item = document.createElement("li");
    try {
      await test();
      item.textContent = `ok: ${name}`;
    } catch (failure) {
      failed++;
      item.textContent = `FAILED: ${name}: ${failure.message}`;
    }
    document.getElementById("results").append(item);
  }
  document.getElementById("summary").textContent =
    `${Object.keys(tests).length - failed} passed, ${failed} failed`;
  document.title = "Done";
})();
