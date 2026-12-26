const sharp=require('sharp')
const fs=require('fs')
const width=560,pageHeight=392,frames=150,height=pageHeight*frames
const raw=fs.readFileSync('build/desktop.bgr')
if(raw.length!==width*height*3)throw Error('Unexpected frame length')
for(let i=0;i<raw.length;i+=3){const blue=raw[i];raw[i]=raw[i+2];raw[i+2]=blue}
const file="package/release/Tuanli-v4.1.0-demo.gif"
sharp(raw,{raw:{width,height,pageHeight,channels:3}})
.gif({delay:Array(frames).fill(40),loop:0,colours:192,dither:0,effort:4})
.toFile(file).then(()=>sharp(file,{animated:true}).metadata())
.then(meta=>{if(meta.pages!==frames||meta.pageHeight!==pageHeight)throw Error('Frame mismatch'); console.log(meta.pages,meta.width,meta.pageHeight)})
.catch(e=>{console.error(e);process.exitCode=1})
