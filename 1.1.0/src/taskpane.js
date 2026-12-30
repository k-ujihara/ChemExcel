// Two checks that tell a fault of the custom function from a fault of LocalImage itself.

const show = text => { document.getElementById("output").textContent = text; };

function shorten(key, value) {
  return typeof value === "string" && value.length > 200
    ? `${value.slice(0, 40)}... (${value.length} characters)` : value;
}

function onClick(id, action) {
  document.getElementById(id).onclick = async () => {
    try {
      show(await action());
    } catch (failure) {
      show(`${failure.code ?? failure.name}: ${failure.message}`);
    }
  };
}

Office.onReady(async () => {
  onClick("write", async () => {
    const image = await structure(document.getElementById("molecule").value);
    return Excel.run(async context => {
      const cell = context.workbook.getActiveCell();
      cell.valuesAsJson = [[image]];
      await context.sync();
      return "Written.";
    });
  });

  onClick("inspect", () => Excel.run(async context => {
    const cell = context.workbook.getActiveCell();
    cell.load("address,formulas,valuesAsJson");
    await context.sync();
    return JSON.stringify({
      address: cell.address,
      formula: cell.formulas[0][0],
      value: cell.valuesAsJson[0][0],
    }, shorten, 2);
  }));

  const status = document.getElementById("status");
  try {
    status.textContent = `RDKit ${await Toolkit.call("version")}, ` +
      `Excel ${Office.context.diagnostics.version} on ${Office.context.diagnostics.platform}`;
  } catch (failure) {
    status.textContent = failure.message;
  }
});
