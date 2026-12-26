<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>团栗 · 角色动作模板</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f5f4ef;color:#19344b;font:15px/1.55 "Microsoft YaHei UI",system-ui,sans-serif}main{max-width:1180px;margin:auto;padding:24px 32px}h1,h2,p{margin:0}h1{font-size:24px;letter-spacing:.04em}h2{font-size:17px;margin-bottom:12px}small,.muted{color:#536977;font-size:13px}.row,header,nav{display:flex;gap:10px;align-items:center;flex-wrap:wrap}header{justify-content:space-between;margin-bottom:22px}.brand{display:inline-block;background:#19344b;color:white;border-radius:12px;padding:6px 11px;font-size:18px;margin-right:12px}button,input,select,textarea{font:inherit;color:inherit}button,select,input[type=text]{border:1px solid #d0d8dc;border-radius:9px;background:white;padding:8px 13px;cursor:pointer}button:hover,button.on{background:#e2f4ee;border-color:#13806f;color:#086451}button.primary{background:#12695c;border-color:#12695c;color:white}button.primary:hover{background:#095647}button:disabled{opacity:.5}nav{margin-bottom:17px}nav button{text-align:left;flex:1;padding:12px 16px;font-weight:700}nav small{display:block;font-weight:400}section{display:grid;grid-template-columns:1.45fr 1fr;gap:18px;align-items:start}article,aside,details{background:white;border:1px solid #e0e4e4;border-radius:18px;padding:18px;min-width:0}#stage{margin-top:14px;border:1px solid #e1e7e5;border-radius:12px;background-color:#f8faf9;background-image:radial-gradient(#dfe7e4 1px,transparent 1px);background-size:16px 16px;position:relative}#stage.dark{background-color:#283744;background-image:none}#stage>small{position:absolute;top:12px;left:12px;padding:2px 8px;background:#ffffffed;border-radius:6px}canvas{display:block;width:100%;height:clamp(305px,46vh,495px);object-fit:contain}#actions{display:grid;grid-template-columns:repeat(6,1fr);gap:7px}#actions button{padding:6px 3px;font-size:14px}#bar{margin:13px 0}input[type=range]{flex:1;min-width:65px}input{accent-color:#117867}input[type=text]{width:100%;cursor:auto}#layerlist{max-height:197px;overflow-y:auto;margin:9px 0 12px;border-block:1px solid #e4e8e7}#layerlist button{width:100%;display:flex;align-items:center;justify-content:space-between;border:none;border-bottom:1px solid #eff0ee;border-radius:0;font-size:14px;padding:7px}#layerlist button span{text-align:left}code{font:12px monospace;color:#586c79}#notes{min-height:70px;background:#f1f7f5;border-radius:12px;padding:11px 14px;margin:12px 0;font-size:14px;color:#23645c}#notes.warn{background:#fff0da;color:#884626}details{margin-top:16px}summary{font-weight:700;cursor:pointer}textarea{width:100%;padding:14px;height:230px;border:1px solid #dde4e2;resize:vertical;border-radius:10px;margin-top:12px;font-size:14px}li{margin:8px 0}.space{margin-left:auto}#role{text-align:right}#tip{margin:13px 0 0;min-height:45px;font-size:14px;color:#425861}a{color:#14695c}
@media(max-width:820px){main{padding:16px}section{grid-template-columns:1fr}nav button{padding:8px 10px;min-width:96px}header{margin-bottom:12px}#actions{grid-template-columns:repeat(4,1fr)}#role{display:none}}
</style>
<main><header><h1><span class="brand">团栗</span>动作模板工坊</h1><div id="role"><b>双足人形 · 双向版</b><br><small>适配团栗双向摆臂版　·　素材只在本机处理</small></div></header>
<nav id="tabs"></nav>
<section><article><div id="actions"></div><div id="stage"><canvas id="canvas"></canvas><small id="badge"></small></div>
<div id="bar" class="row"><button id="play">暂停</button><input id="time" type="range" value="0" min="0" aria-label="动作帧"><select id="speed" aria-label="速度"><option value=".25">0.25 倍</option><option value=".5">0.5 倍</option><option value="1" selected>原速</option></select></div>
<div class="row"><label><input type="checkbox" id="joints">关节点</label><label><input type="checkbox" id="flip">反向漫游</label><label><input type="checkbox" id="dark">深色底</label><button class="space" id="shot">姿势 PNG</button><button id="sequence" title="导出透明 PNG 帧，供逐帧参考">序列 ZIP</button></div><p id="tip"></p>
</article><aside><h2>替换角色部件</h2><input type="text" id="name" aria-label="角色名" maxlength="24">
<div id="notes" role="status"></div><div class="row"><button id="all">批量替换 PNG</button><button id="reset">还原底模</button></div>
<div id="layerlist"></div><input type="file" id="files" multiple accept="image/png" hidden>
<button class="primary" style="width:100%" id="save">导出原图角色包　↓</button>
<button id="marked" style="margin-top:8px;width:100%;color:#086451;background:#e2f4ee;border-color:#a1d5c7">导出带中文标注的角色包　↓</button>
<p class="muted" style="margin-top:7px">每张 PNG 左侧显示部位、视角和位置示意。导入完整 ZIP 时标注自动隐藏。本页也可直接批量读取带标注的 PNG。</p>
<p class="muted" style="margin-top:10px">点击某一行可替换单个部件。仅替换已选图层，其余保留底模。关闭网页前请导出 ZIP。预览中的朝向、关节点和播放速度不会写入角色包。</p>
</aside></section>
<details open><summary>给绘图 AI 的制作说明 · 随模板切换</summary><textarea id="prompt" readonly></textarea><button id="copy">复制制作说明</button></details>
<details><summary>从角色参考图到成品</summary><ol>
<li>先选合适的体型。保持我的角色、人物比例、手脚形状和原设定。选「基准」并打开关节点，导出静态姿势，和角色原图、下方说明一起交给绘图工具。导出的姿势图只供对照。</li>
<li>解压所选底模 ZIP。用支持透明图层的绘图软件按部件原位置描画或对齐，关节两侧各补齐一段，逐层导出 PNG。身体部件保留整张画布。键盘与鼠标按原文件尺寸制作。只改纹理时无需调整关节。</li>
<li>批量选中对应的 PNG。逐个检查九个动作，重点看肩肘与腋下、腰胯、脚底、腕部与鼠标。键盘空格靠近角色，鼠标滚轮和按键朝画面下方。预览读的是团栗采样的动作，桌面实际步幅、互动时机受程序控制。</li>
<li>给新角色取名并导出 ZIP。进入团栗「形象与动作」选择该 ZIP，保持「自动互动」。如比例变化大，在团栗中重新调整关节点。双向素材需使用配套的团栗双向摆臂版。</li>
<li>可在 ZIP 根目录另放完整透明姿势图。feed.png 用于投喂，lie.png / prone.png 用于休息，wave.png 用于击掌或挥手，happy.png 用于摸头和开心。它们不是独立的连续动作轨道。导入后逐项检查实际触发。半身角色适合另做整图动作包。</li>
</ol></details>
</main>
<script>
const data=__DATA__, el=id=>document.getElementById(id),c=el('canvas'),g=c.getContext('2d');
const bones=['body','head','leftUpperArm','leftForearm','rightUpperArm','rightForearm','leftThigh','leftShin','rightThigh','rightShin','leftHand','rightHand','leftFoot','rightFoot','keyboard','mouse'];
const human=['躯干','头','左上臂','左前臂','右上臂','右前臂','左大腿','左小腿','右大腿','右小腿','左手','右手','左脚','右脚','键盘','鼠标'];
const animal=['躯干与尾','头','远前腿上段','远前腿下段','近前腿上段','近前腿下段','近后腿上段','近后腿下段','远后腿上段','远后腿下段','远前爪','近前爪','近后爪','远后爪','键盘','鼠标'];
const names=['基准','呼吸','挥手','行走','打字','开心','跳舞','指向','鞠躬','键鼠','转身','往返'];
const tips=['制作部件请对齐基准帧。单独下载的姿势 PNG 不包括分层和关节配置。','看颈部、头发和肩部的遮挡是否连续。','观察上臂和前臂能否顺畅抬起，有没有露出透明缝。','原地检查左右脚交替与手脚反向摆动。实际桌面移动由团栗驱动。','空格键靠近角色。手腕落在按键区域，敲击时键盘应保持静止。','抬臂时检查袖口和肩膀。脸部表情需另做素材。','检查左右晃动时腰部、腿根和配饰是否连贯。','检查手臂伸展时的腋下和手腕。','观察低头时头发、领口和身体是否穿插。','画面右手从键盘抬起、握鼠、回位。注意手掌应盖住鼠标上半部。','左右侧身通过中间角度转回正面。拖动滑块检查头、腰、脚的位置。','按海盐鲸步态模拟往返。地面刻度可帮助判断脚底是否滑动。实际桌面速度由团栗控制。'];
const desc=['双足人形沿用豆包的关节。近手露手背，远手露掌侧，拇指朝前。袖口盖腕，裤脚盖鞋。键鼠动作自动使用手背。','头和躯干画在同一块 body.png 上。脸、腰身、衣服和背带连为整体，不单拆头。','身体向画面右侧，四肢前后错开，头朝右前，尾巴连在躯干上。近侧和远侧肢体区分明暗。'];
let id=0,act=11,m,frame=0,playing=true,last=0,single=null,images=new Map(),pending=false;
const fmt=n=>String(n).padStart(2,'0');
const decode=b=>Uint8Array.from(atob(b),v=>v.charCodeAt(0));
const str=s=>new TextEncoder().encode(s);
for(const item of data){item.changes={};item.title=item.meta.name}
function note(s,warn=false){el('notes').textContent=s;el('notes').className=warn?'warn':''}
function showStatus(){note(m.meta.canvas.join(' × ')+' px　·　'+m.meta.layers.length+' 层　·　已替换 '+Object.keys(m.changes).length+' 层。'+desc[id])}
function img(src){if(!images.has(src)){let i=new Image;i.src='data:image/png;base64,'+src;images.set(src,i)}return images.get(src)}
function anchors(model,l){
 if(model.code!=='01-Human')return '';
 const k=bones.indexOf(l.bone),p=model.rig.Points;
 const at=j=>'('+Math.round(p[j*2]*model.meta.canvas[0])+', '+Math.round(p[j*2+1]*model.meta.canvas[1])+')';
 if(k>=14)return '左上角 ('+l.left+', '+l.top+')';
 if(k<2)return k?'颈点 '+at(0):'肩 '+at(1)+' / '+at(4);
 if(k>=10)return (k<12?'腕 ':'踝 ')+at(3+3*(k-10));
 const j=1+Math.floor((k-2)/2)*3+k%2;
 return at(j)+' → '+at(j+1);
}
function pick(i){
 id=i;m=data[i];el('name').value=m.title;el('flip').parentElement.lastChild.textContent=i===0?'反向漫游':'反向预览';
 c.width=m.meta.canvas[0];c.height=m.meta.canvas[1];
 Array.from(el('tabs').children).forEach((b,k)=>b.classList.toggle('on',k===i));
 for(let a of [10,11])el('actions').children[a].disabled=!m.turn;
 showStatus();list();select(!m.turn&&act>=10?3:act);
 const rows=m.meta.layers.map(l=>l.file+'　'+label(l)+'　'+l.width+' × '+l.height+' px　'+anchors(m,l)).join('\n');
 el('prompt').value='请根据我的角色原图和所附关节基准图制作团栗桌宠分层素材。保持原图的脸型、发型、衣服、材质和色彩。'+desc[i]+(i===2?'':i===1?'\n正面、向左过渡 mid-、向左侧身 side-，右转由程序镜像。':'\n分五套视角，未加前缀的是正面；mid- 是向画面左侧转约 22° 的过渡；side- 是朝左 45° 的侧身。头、肩、腰和鞋尖方向一致。侧身时画面左边的肢体在远侧，明度略低，右边的肢体在近侧。侧身四肢均按正面图的关节坐标单独绘制，保留原画布，另绘 midRight- 和 sideRight- 两套朝右图层，画面左边为近侧。保留原发缝、围巾搭法和光源方向。近侧手露出手背，远侧手露出掌侧，掌心朝大腿，两手拇指朝行进方向。不要把行走帧直接裁成分件。')+'\n画布 '+m.meta.canvas[0]+' × '+m.meta.canvas[1]+' 像素，身体各部件严格对齐原模板，同一相机与缩放。使用透明 RGBA PNG，按文件名分别交付，保持空白区域和关节位置。不要把部件拼成一张图。左右以画面为准。所有被遮挡的皮肤、衣服、四肢要补全，转轴周围要有同色圆弧重叠，去掉关节圆点、描边接缝、地面、投影与文字。键盘和鼠标保留模板原件即可。\n\n文件清单（坐标按原始画布左上角为零点，单位像素）\n'+rows;
}
function label(l){return ({side:'左转 · ',mid:'左过渡 · ',sideRight:'右转 · ',midRight:'右过渡 · '}[l.view]||'')+boneLabel(l)}
function boneLabel(l){let k=bones.indexOf(l.bone);
 if(id===0&&(k===10||k===11)&&l.view.startsWith('side')){
   const near=(k===10)===(l.view==='sideRight');
   return human[k]+(near?' · 手背':' · 掌侧');
 }
 return id===2?animal[k]:id===1&&k===0?'头身整体':human[k]}
function choose(layer){single=layer;el('files').multiple=!layer;el('files').value='';el('files').click()}
function list(){
 el('layerlist').replaceChildren();
 for(let l of m.meta.layers){
  let b=document.createElement('button'),code=document.createElement('code');b.append((m.changes[l.file]?'✓ ':'')+label(l));code.textContent=l.file;b.append(code);
  b.title=l.width+' × '+l.height+' px';b.onclick=()=>choose(l);el('layerlist').append(b);img(m.changes[l.file]||m.textures[l.file]);
 }
}
data.forEach((d,i)=>{let b=document.createElement('button');b.textContent=d.meta.name;let s=document.createElement('small');s.textContent=['01-Human · 13 关节点 · 48 张分件','胶囊与方块角色','猫狗与四足动物'][i];b.append(s);b.onclick=()=>pick(i);el('tabs').append(b)});
names.forEach((s,i)=>{let b=document.createElement('button');b.textContent=s;b.onclick=()=>select(i);el('actions').append(b)});
function select(a){if(a>=10&&!m.turn)return;
 act=a;frame=0;c.width=m.meta.canvas[0]+(a===11?672:0);
 el('time').max=a===11?159:a===10?23:a?m.tracks[a-1].length-1:0;el('tip').textContent=tips[a];playing=a!==0;last=0;el('play').disabled=!a;el('sequence').disabled=!a||a===11;el('time').disabled=!a;Array.from(el('actions').children).forEach((b,k)=>b.classList.toggle('on',k===a));draw()}
function drawHand(ctx,model,pose,k){
 if(!model.hands||!pose?.palms?.length)return false;
 if(k===10||k===11)return true;
 if(k===3||k===5){
   const h=pose.palms[(k-3)/2],sheet=img(model.hands);
   if(sheet.naturalWidth){
     ctx.save();ctx.transform(...h.map);
     ctx.drawImage(sheet,(h.frame%7)*180,Math.floor(h.frame/7)*144,180,144,-30,-10,60,48);
     ctx.restore();
   }
 }
 return false;
}
function draw(){
 const f=Math.floor(frame),w=m.meta.canvas[0],h=c.height,desk=act===4||act===9;
 let pose=act===10?m.turn[f]:act===11?null:act?m.tracks[act-1][f]:null,dx=0,mirror=false,reverse=el("flip").checked;
 if(act===11){
    const n=f%80,dir=(f<80?1:-1)*(reverse?-1:1),t=Math.min(n/24,3);
    const travel=(t-Math.sin(t*4*Math.PI)/(4*Math.PI))*224;
    dx=dir===1?travel:672-travel;
    if(n<72){pose=(dir===1&&m.rightTrack?m.rightTrack:m.tracks[2])[n%24];mirror=dir===1&&!m.rightTrack}
    else {let j=Math.round((n-72)*23/8);pose=(m.movingTurn||m.turn)[dir===1?23-j:j];mirror=pose.flip}
 }else if(reverse&&act===10)pose=m.turn[23-f];
 else if(reverse&&act===3&&m.rightTrack)pose=m.rightTrack[f];
 if(act===10)mirror=pose.flip;
 if(!m.rightTrack&&act!==10&&act!==11)mirror=reverse;
 g.clearRect(0,0,c.width,h);g.save();
 if(act===11){g.fillStyle='#91a6b0';g.fillRect(12,m.meta.groundY,c.width-24,2);for(let x=32;x<c.width;x+=48)g.fillRect(x,m.meta.groundY,2,x%192===32?20:11)}
 g.translate(dx,0);if(mirror){g.translate(w,0);g.scale(-1,1)}
 const matrix=pose&&pose.matrix;
 for(const l of m.meta.layers){
   let k=bones.indexOf(l.bone);
   let v=matrix?(k===1?pose.head:pose.body):0;
   if(k>1&&v===1)v=2;
   if(l.view!==['front','mid','side'][v]+(v&&pose.right?'Right':''))continue;
   if((desk&&l.hideAtDesk)||(!desk&&k>=14))continue;
   let im=img(m.changes[l.file]||m.textures[l.file]);if(!im.naturalWidth)continue;
   if(desk&&drawHand(g,m,pose,k))continue;
   g.save();if(matrix){g.transform(...matrix.slice(6*k,6*k+6))}else if(pose){g.translate(pose[3*k+1],pose[3*k+2]);g.rotate(pose[3*k])}
   g.drawImage(im,l.left,l.top,l.width,l.height);g.restore();
 }
 if(el('joints').checked){
   const node=i=>{let k=i===0?0:2+Math.floor((i-1)/3)*2+((i-1)%3===2?1:0),x=m.rig.Points[i*2]*w,y=m.rig.Points[i*2+1]*h;
    if(!pose)return [x,y];if(matrix){let [a,b,c,d,u,v]=matrix.slice(6*k,6*k+6);return [a*x+c*y+u,b*x+d*y+v]}let s=Math.sin(pose[3*k]),r=Math.cos(pose[3*k]);return [x*r-y*s+pose[3*k+1],x*s+y*r+pose[3*k+2]]};
   for(let j=0;j<(desk?2:4);j++){
    let i=j*3+1;g.beginPath();g.moveTo(...node(0));g.lineTo(...node(i));g.lineTo(...node(i+1));g.lineTo(...node(i+2));g.lineWidth=5;g.strokeStyle='#152d41';g.stroke();g.lineWidth=2;g.strokeStyle='#ffed86';g.stroke();
   }
   for(let i=0;i<(desk?7:13);i++){g.beginPath();g.arc(...node(i),8,0,Math.PI*2);g.fillStyle='#ffdd53';g.strokeStyle='#19344B';g.lineWidth=3;g.fill();g.stroke()}
 }
 g.restore();
 el('time').value=Math.floor(frame);el('badge').textContent=names[act]+'　'+fmt(Math.floor(frame)+1)+' / '+fmt(Number(el('time').max)+1);el('play').textContent=playing?'暂停':'播放';
}
function step(t){if(playing&&act&&last){let n=Number(el('time').max)+1;frame=(frame+(t-last)*.001*Number(el('speed').value)*(act===3||act===11?24/.86:24))%n}
 last=t;draw();requestAnimationFrame(step)}
el('time').oninput=e=>{playing=false;frame=Number(e.target.value);draw()};
el('play').onclick=()=>{last=0;playing=!playing};el('dark').onchange=e=>el('stage').classList.toggle('dark',e.target.checked);
el('name').oninput=e=>m.title=e.target.value;
el('copy').onclick=async()=>{el('prompt').select();try{await navigator.clipboard.writeText(el('prompt').value)}catch{if(!document.execCommand('copy'))return}el('copy').textContent='已复制';setTimeout(()=>el('copy').textContent='复制制作说明',1400)};
el('all').onclick=()=>choose(null);
el('reset').onclick=()=>{if(Object.keys(m.changes).length&&!confirm('还原当前底模会移除本页里替换的部件。继续吗？'))return;m.changes={};m.title=m.meta.name;pick(id)};
function save(blob,filename){
 let link=document.createElement('a'),url=URL.createObjectURL(blob);link.href=url;link.download=filename;link.click();setTimeout(()=>URL.revokeObjectURL(url),4000)
}
el('shot').onclick=async()=>{
 let curr=m;if(curr.hands)await img(curr.hands).decode();await Promise.all(curr.meta.layers.map(l=>img(curr.changes[l.file]||curr.textures[l.file]).decode()));draw();
 const key=curr.code+'-'+names[act]+'-'+fmt(Math.floor(frame)+1)+'.png';c.toBlob(blob=>save(blob,key))
};
async function replaceFiles(files,only=null){
 const target=m;let updates={},skipped=0;
 if(files.length>48)throw Error('请只选择一个角色的部件。');
 for(const file of files){
    const l=only||target.meta.layers.find(x=>x.file.toLowerCase()===file.name.toLowerCase());if(!l){skipped++;continue}
    if(file.size>24*1024*1024)throw Error(file.name+' 超过 24 MB');
    const hdr=new DataView(await file.slice(0,24).arrayBuffer());
    if(hdr.byteLength!==24||hdr.getUint32(0)!==0x89504e47||hdr.getUint32(4)!==0x0d0a1a0a)throw Error(file.name+' 请使用 PNG');
    const size=cardSize(l),marked=hdr.getUint32(16)===size.width&&hdr.getUint32(20)===size.height;
    if(!marked&&(hdr.getUint32(16)!==l.width||hdr.getUint32(20)!==l.height))throw Error(file.name+' 需要 '+l.width+' × '+l.height+' 像素。请保持原画布与留白。');
    const buf=document.createElement('canvas');buf.width=l.width;buf.height=l.height;
    const ctx=buf.getContext('2d'),bitmap=await createImageBitmap(file);
    if(marked){
      ctx.drawImage(bitmap,0,0,1,1,0,0,1,1);
      const first=ctx.getImageData(0,0,1,1).data;
      const hex=[...first.slice(0,3)].map(n=>n.toString(16).padStart(2,'0')).join('');
      if(['087967','ae5422','3a59a4'][data.indexOf(target)]!==hex){bitmap.close();throw Error(file.name+' 的标注与体型不匹配。')}
      ctx.clearRect(0,0,l.width,l.height);
      ctx.drawImage(bitmap,size.x,size.y,l.width,l.height,0,0,l.width,l.height);
    }else ctx.drawImage(bitmap,0,0);
    bitmap.close();
    const pix=ctx.getImageData(0,0,l.width,l.height).data;
    let solid=0,empty=0;
    for(let k=3;k<pix.length;k+=4){if(pix[k]>=40)solid++;if(!pix[k])empty++}
    if(!solid||!empty)throw Error(file.name+' 必须包含可见部件和透明留白。');
    updates[l.file]=buf.toDataURL('image/png').split(',')[1];
 }
 if(!Object.keys(updates).length)throw Error('没有匹配的部件。请按列表命名，或逐个选择替换。');
 Object.assign(target.changes,updates);
 if(m===target){list();showStatus();if(skipped)el('notes').textContent+=' 已忽略 '+skipped+' 个未匹配文件。'}
}
el('files').onchange=async e=>{if(!e.target.files.length)return;el('marked').disabled=el('save').disabled=true;
 try{await replaceFiles([...e.target.files],single)}catch(err){note('本次未替换。'+err.message,true)}
 finally{el('marked').disabled=el('save').disabled=false}};
const crcTable=Array.from({length:256},(_,n)=>{let v=n;for(let j=0;j<8;j++)v=(v>>>1)^((v&1)?0xedb88320:0);return v>>>0});
function crc(bytes){let k=0xffffffff;for(let x of bytes)k=(k>>>8)^crcTable[(k^x)&255];return (k^0xffffffff)>>>0}
// Keep the reference rail outside the runtime source rectangle.
const rail=320;
function cardSize(l){
 const w=Math.max(380,l.width),h=Math.max(640,l.height);
 return {width:rail+w,height:h,x:rail+Math.floor((w-l.width)/2),y:Math.floor((h-l.height)/2)};
}
function tagFor(l){
 const k=bones.indexOf(l.bone);
 if(k>=14)return '键鼠互动';
 if(l.view==='midRight')return '右转过渡';
 if(l.view==='sideRight')return '右向 45°'+(k>1?(l.bone.startsWith('right')?'   ·   远侧':'   ·   近侧'):'');
 if(l.view==='mid')return '转身过渡';
 if(l.view==='side')return '左向 45°'+(k>1?(l.bone.startsWith('left')?'   ·   远侧':'   ·   近侧'):'');
 return id===2?'四足侧身':'正面';
}
function inkBounds(im){
 const tile=document.createElement('canvas');tile.width=im.width;tile.height=im.height;
 const ctx=tile.getContext('2d');ctx.drawImage(im,0,0);
 const rgba=ctx.getImageData(0,0,tile.width,tile.height).data;
 let left=tile.width,top=tile.height,right=-1,bottom=-1;
 for(let y=0;y<tile.height;y++)for(let x=0;x<tile.width;x++){
   if(rgba[(y*tile.width+x)*4+3]<12)continue;
   left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y);
 }
 if(right<left)throw Error('部件为空');
 return {left,top,w:right-left+1,h:bottom-top+1}
}
function card(model,l,i,pics){
 const size=cardSize(l),page=document.createElement('canvas');
 page.width=size.width;page.height=size.height;
 const ctx=page.getContext('2d'),h=page.height;
 const dark='#163249',muted='#566d7c',accent=['#087967','#ae5422','#3a59a4'][id];
 function rect(x,y,w,h,color){ctx.fillStyle=color;ctx.fillRect(x,y,w,h)}
 function write(text,x,y,px,weight,color,max=268){
   ctx.fillStyle=color;ctx.font=weight+' '+px+'px "Microsoft YaHei UI",sans-serif';ctx.fillText(text,x,y,max)
 }
 rect(0,0,rail,h,'#f4f6f4');rect(0,0,rail,6,accent);
 write(model.title.trim()||model.meta.name,24,42,17,600,accent,202);
 write(fmt(i+1)+' / '+model.meta.layers.length,234,42,15,600,muted,70);
 write(boneLabel(l),22,101,42,700,dark);
 write(tagFor(l),24,140,21,600,accent);
 write(l.file,24,174,17,400,muted);
 rect(24,196,272,1,'#d5dfdf');
 const icon=pics[l.file],b=inkBounds(icon);
 const sizeY=h>=760?196:140;
 rect(22,216,276,sizeY,'#ffffff');
 const k=Math.min(238/b.w,(sizeY-22)/b.h);
 ctx.drawImage(icon,b.left,b.top,b.w,b.h,160-b.w*k/2,216+(sizeY-b.h*k)/2,b.w*k,b.h*k);
 const top=216+sizeY+41;
 write(anchors(model,l)||'部位示意',24,top,16,600,muted);
 const desk=bones.indexOf(l.bone)>=14,[cw,ch]=model.meta.canvas;
 const pose=l.view==='sideRight'?model.turn[23]:l.view==='midRight'?model.turn[15]:l.view==='side'?model.turn[0]:l.view==='mid'?model.turn[8]:desk?model.tracks[8][36]:null;
 const basis=pose&&pose.matrix, scale=Math.min(260/cw,(h-top-63)/(desk?ch*.83:ch));
 ctx.save();ctx.translate((rail-cw*scale)/2,top+10);ctx.scale(scale,scale);
 function place(piece){
   let idx=bones.indexOf(piece.bone);if(desk&&drawHand(ctx,model,pose,idx))return;ctx.save();
   if(basis)ctx.transform(...basis.slice(idx*6,idx*6+6));
   else if(pose){ctx.translate(pose[3*idx+1],pose[3*idx+2]);ctx.rotate(pose[3*idx])}
   ctx.drawImage(pics[piece.file],piece.left,piece.top,piece.width,piece.height);
   ctx.restore()
 }
 ctx.globalAlpha=.22;
 for(const piece of model.meta.layers){
   const idx=bones.indexOf(piece.bone);
   if(piece===l||desk&&piece.hideAtDesk||!desk&&idx>=14)continue;
   const view=idx>1?l.view.replace('mid','side'):l.view;
   if(piece.view===view)place(piece);
 }
 ctx.globalAlpha=1;place(l);ctx.restore();
 rect(24,h-46,272,1,'#d5dfdf');
 write('原图   '+l.width+' × '+l.height+' px',24,h-17,15,500,muted);
 write('团栗',255,h-17,15,600,accent);
 // Only the PNG region to the right of the rail is loaded as a texture.
 ctx.drawImage(icon,size.x,size.y);
 return decode(page.toDataURL('image/png').split(',')[1])
}
async function annotated(model){
 const pics=Object.fromEntries(model.meta.layers.map(l=>[l.file,img(model.changes[l.file]||model.textures[l.file])]));
 await Promise.all(Object.values(pics).map(pic=>pic.decode()));
 if(m!==model)throw Error('已切换模板，请重新导出。');
 const layers=model.meta.layers.map(l=>{let {x,y}=cardSize(l);return {...l,x,y,w:l.width,h:l.height}});
 const files={'pack.json':str(JSON.stringify({...model.meta,name:model.title.trim()||model.meta.name,layers},null,2)),'skeleton.rig.json':str(JSON.stringify(model.rig))};
 let total=0;
 for(let i=0;i<layers.length;i++){
   const l=model.meta.layers[i];
   files[l.file]=card(model,l,i,pics);total+=files[l.file].length;
 }
 if(total>95*1024*1024)throw Error('标注包超过团栗大小上限，请用普通导出。');
 return zipFiles(files)
}
el('marked').onclick=async()=>{
 const model=m,button=el('marked');button.disabled=true;button.textContent='正在生成部件标注…';
 try{
  const archive=await annotated(model);
  save(archive,(model.title.trim()||model.code).replace(/[\\/:*?"<>|]/g,'_')+'-带标注.zip');
  note('已生成带标注的角色包。解压可以查看中文名，导入时选择整个 ZIP。')
 }catch(error){note(error.message,true)}
 finally{button.disabled=false;button.textContent='导出带中文标注的角色包　↓'}
};
function archive(model){
 const label=model.title.trim()||model.meta.name;
 const files={'pack.json':str(JSON.stringify({...model.meta,name:label},null,2)),'skeleton.rig.json':str(JSON.stringify(model.rig))};
 for(let l of model.meta.layers)files[l.file]=decode(model.changes[l.file]||model.textures[l.file]);
 return zipFiles(files)
}
function zipFiles(files){
 let parts=[],central=[],offset=0,total=0,count=0;
 for(const [fname,bytes] of Object.entries(files)){
   const name=str(fname),size=bytes.length,sum=crc(bytes);
   const header=new Uint8Array(30),d=new DataView(header.buffer);
   d.setUint32(0,0x04034b50,true);d.setUint16(4,20,true);d.setUint16(6,2048,true);d.setUint16(12,33,true);d.setUint32(14,sum,true);d.setUint32(18,size,true);d.setUint32(22,size,true);d.setUint16(26,name.length,true);
   const dir=new Uint8Array(46);let dv=new DataView(dir.buffer);dv.setUint32(0,0x02014b50,true);dv.setUint16(4,20,true);dir.set(header.subarray(4,30),6);dv.setUint32(42,offset,true);
   parts.push(header,name,bytes);central.push(dir,name);offset+=30+name.length+size;total+=46+name.length;count++;
 }
 const end=new Uint8Array(22),e=new DataView(end.buffer);e.setUint32(0,0x06054b50,true);e.setUint16(8,count,true);e.setUint16(10,count,true);e.setUint32(12,total,true);e.setUint32(16,offset,true);
 return new Blob([...parts,...central,end],{type:'application/zip'});
}
el('save').onclick=()=>{const filename=(m.title.trim()||m.code).replace(/[\\/:*?"<>|]/g,'_')+'.zip';save(archive(m),filename);note('已生成 '+filename+'。在团栗「形象与动作」里选择这份 ZIP，再选「自动互动」。')};
el('sequence').onclick=async()=>{
 const model=m,k=act;if(!k||k===11)return;
 const prev=frame,was=playing;playing=false;el('sequence').disabled=true;
 try{
  if(model.hands)await img(model.hands).decode();await Promise.all(model.meta.layers.map(l=>img(model.changes[l.file]||model.textures[l.file]).decode()));
  if(model!==m||k!==act)return;
  const files={};
  for(let f=0;f<(k===10?24:model.tracks[k-1].length);f++){
   frame=f;draw();files['pose-'+fmt(f+1)+'.png']=decode(c.toDataURL('image/png').split(',')[1]);
  }
  files['Readme.txt']=str('动作参考 · '+names[k]+'。'+(k===11?'160 张，往返漫游':k===10?'24 张，双向转身参考':k===3?'24 张，0.86 秒一轮':'72 张，3 秒采样')+'。供逐帧重绘参考。要导入团栗，请在工坊中导出角色包。');
  save(zipFiles(files),model.code+'-'+names[k]+'-参考序列.zip');note('参考序列已生成。导入团栗请另行导出角色 ZIP。')
 }catch(e){note('序列导出失败。'+e.message,true)}
 finally{if(model===m&&k===act){frame=prev;playing=was;last=0;draw()}el('sequence').disabled=!act||act===11}
};
img(data[0].hands);pick(0);select(11);requestAnimationFrame(step);
</script></html>




