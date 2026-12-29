// Optional regeneration. The normal Windows build uses the checked-in ICO.
const fs = require('node:fs');
const path = require('node:path');
const { Resvg } = require('@resvg/resvg-js');
const svg = fs.readFileSync(path.join(__dirname, 'AudioDeck.svg'));
const sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
const frames = sizes.map(value => new Resvg(svg, {
  fitTo: { mode: 'width', value }
}).render().asPng());

async function buildIcon() {
  const { default: encode } = await import('png-to-ico');
  fs.writeFileSync(path.join(__dirname, 'AudioDeck.ico'), await encode(frames));
}
buildIcon().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
