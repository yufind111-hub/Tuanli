const sharp = require('sharp')
const fs = require('node:fs')
const raw = fs.readFileSync('build/preview.rgb')
const frames = 288, width = 384, pageHeight = 328
const height = pageHeight * frames
if (raw.length !== width * height * 3) throw Error('Missing frames')
sharp(raw, { raw: { width, height, channels: 3, pageHeight } })
  .gif({ delay: Array(frames).fill(50), colours: 192, dither: 0, effort: 4, loop: 0 })
  .toFile('dist/Tuanli.gif')
  .then(() => sharp('dist/Tuanli.gif', { animated: true }).metadata())
  .then(m => {
    if (m.pages !== frames || m.pageHeight !== pageHeight) throw Error('Invalid animation')
    console.log('Preview: ' + m.pages + ' frames at ' + m.width + 'x' + m.pageHeight)
  })
  .catch(e => { console.error(e); process.exitCode = 1 })
