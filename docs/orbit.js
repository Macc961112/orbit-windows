'use strict';
const $=q=>document.querySelector(q);
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
// Render the poster once. Only the small satellite moves.
function poster(){
 const c=$('canvas'), ctx=c.getContext('2d'), n=c.width, frame=ctx.createImageData(n,n);
 let seed=127;
 const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
 const waves=Array.from({length:1024},rand);
 const noise=x=>{x+=2048;const i=x|0,t=x-i;return waves[i&1023]*(1-t)+waves[(i+1)&1023]*t};
 const clamp=x=>Math.min(1,Math.max(0,x));
 for(let j=0;j<n;j++)for(let i=0;i<n;i++){
   const x=(i-n/2)/(.349*n),y=(j-n/2)/(.349*n),r=Math.hypot(x,y),k=(j*n+i)*4;
   if(r>1.41)continue;
   const grain=rand()+rand()-1;
   if(r>1){
     let a=Math.exp(-14*(r-1))*(.21-.11*x-.09*y);
     frame.data.set([255,64,17,255*clamp(a+grain*.035)],k);continue;
   }
   const z=Math.sqrt(1-r*r),u=.45*x+.89*y+.17*z+.028*Math.sin(x*5+z*2);
   const v=u+.025*noise(u*12)+.008*noise(48*u+x*1.6)+.0018*noise(113*u+z*6);
   const bands=.28*noise(21*v)+.25*noise(62*v)+.3*noise(170*v)+.17*noise(520*v);
   const edge=Math.pow(r,27), light=clamp(.39-.57*x-.68*y-.17*z+.19*bands);
   const glow=light**1.5, rim=Math.pow(r,240), grit=grain*(10+58*light);
   frame.data[k]=10+glow*286+edge*36+rim*134+grit;
   frame.data[k+1]=10+glow*(25+bands*77)+edge*48+rim*148+grit*.65;
   frame.data[k+2]=13+glow*(3+bands*16)+edge*44+rim*116+grit*.52;
   frame.data[k+3]=255;
 }
 ctx.putImageData(frame,0,0);
}
poster();
const moon=$('#moon');
function orbit(ms){
 const t=2.08+(ms%56000)/56000*2*Math.PI;
 moon.setAttribute('transform','rotate(-32 500 500) translate('+(500+549*Math.cos(t))+' '+(500+155*Math.sin(t))+')');
 if(!reduced)requestAnimationFrame(orbit);
}
orbit(0);
const names=['CPU','GPU','RAM','TEMP'],colors=['#65f6e5','#b5a2ff','#ffbc85','#ff8d79'];
const meters=$('.meters'),panel=$('#panel'),view=$('#view'),demo=$('#demo');
const el=(tag,text)=>{const a=document.createElement(tag);a.textContent=text;return a};
const add=(tag,text)=>view.appendChild(el(tag,text));
const btn=(text,action)=>{const b=add('button',text);b.onclick=action;return b};
let mode='',setting=0,playing=false;
const themes=['Aurora','Obsidiana','Hielo','Neón'];
const palette=['#244653,#101928,#30284c','#2f343b,#121317,#282a31','#427585,#25415b,#37617a','#38215f,#141237,#115148'];
function theme(i){
 setting=i;
 demo.style.setProperty('--glass','linear-gradient(112deg,'+palette[i].split(',').map(x=>x+'f7').join(',')+')');
}
let values=[34,62,47,51];
function live(){
 const now=new Date();
 $('.time strong').textContent=now.toLocaleTimeString('es-ES',{hour12:false});
 $('.time span').textContent=now.toLocaleDateString('es-ES',{weekday:'short',day:'2-digit',month:'short'});
 if(!reduced)values=values.map((v,i)=>[34,62,47,51][i]+Math.round(Math.sin(now/3800+i*9)*[11,7,2,3][i]));
 meters.replaceChildren();
 names.forEach((name,i)=>{
  const circle=el('div','');circle.className='meter';circle.style.setProperty('--amount',values[i]+'%');circle.style.setProperty('--c',colors[i]);
  const v=el('div',values[i]+(i===3?'°C':'%'));v.append(el('small',name));circle.append(v);meters.append(circle);
 });
}
live();setInterval(live,1000);
function closeDemo(){
 panel.hidden=true;mode='';
 document.querySelectorAll('[data-show]').forEach(b=>b.setAttribute('aria-expanded','false'));
}
function show(next){
 closeDemo();mode=next;panel.hidden=false;
 panel.classList.toggle('right',['gear','meters','time','music'].includes(mode));
 const source=$('[data-show="'+mode+'"]');if(source)source.setAttribute('aria-expanded','true');
 view.replaceChildren();
 const titles={home:'Inicio',search:'Buscar en la demo',work:'Espacios',folders:'Explorador · 3 ventanas',music:'Multimedia',gear:'Ajustes rápidos',time:'Hoy',meters:'Rendimiento'};
 add('h3',titles[mode]);
 if(mode==='home'){
  btn('Buscar aplicaciones',()=>show('search'));btn('Abrir espacios',()=>show('work'));btn('Ver rendimiento',()=>show('meters'));btn('Cambiar tema',()=>show('gear'));
 }else if(mode==='gear'){
  add('p','Elige un tema para esta barra.');
  themes.forEach((t,i)=>btn(t+(i===setting?'   ✓':''),()=>{theme(i);show('gear')}).classList.toggle('on',i===setting));
 }else if(mode==='meters'){
  add('p','La aplicación consulta el equipo cada segundo. Esta demo usa valores de ejemplo.');
  add('p','TEMP muestra la temperatura de la GPU NVIDIA. En Orbit también puedes ver VRAM y consumo.');
 }else if(mode==='search'){
  const input=add('input','');input.placeholder='Escribe «editor»';input.setAttribute('aria-label','Filtrar ejemplos');
  const ul=add('ul','');input.oninput=()=>{let options=['Editor de vídeo','Editor de código','Explorador','Calculadora'].filter(t=>t.toLowerCase().includes(input.value.toLowerCase()));ul.replaceChildren(...(options.length?options:['Sin coincidencias']).map(x=>el('li',x)))};input.oninput();input.focus({preventScroll:true});
 }else if(mode==='work'){
  const text=add('p','Selecciona un grupo para ver qué abrirías con un clic.');
  ['Trading','Desarrollo','Edición'].forEach((t,i)=>btn(t,()=>{text.textContent=['Gráficos y calendario económico','Editor de código y terminal','Editor de vídeo y grabador'][i]}));
 }else if(mode==='folders'){
  const text=add('p','Elige una ventana del mismo icono.');
  ['Descargas','Documentos','Imágenes'].forEach(t=>btn(t,()=>{text.textContent='Ventana activa · '+t;view.querySelectorAll('button').forEach(b=>b.classList.toggle('on',b.textContent===t))}));
 }else if(mode==='time')add('p',new Date().toLocaleDateString('es-ES',{dateStyle:'full'}));
 else {add('p','Controles de reproducción simulados, sin audio.');btn(playing?'Pausar':'Reproducir',()=>{playing=!playing;show('music')});}
}
document.querySelectorAll('[data-show]').forEach(b=>b.onclick=()=>mode===b.dataset.show?closeDemo():show(b.dataset.show));
$('.close').onclick=closeDemo;
document.addEventListener('keydown',e=>{if(e.key==='Escape')closeDemo()});
document.addEventListener('click',e=>{if(!demo.contains(e.target))closeDemo()},{capture:true});
