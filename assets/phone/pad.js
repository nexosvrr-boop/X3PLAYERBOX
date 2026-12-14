'use strict';
(() => {
const $ = id => document.getElementById(id);
const play = $('play'), keys = $('keys'), sheet = $('sheet');
let ticket = location.hash.slice(1);
history.replaceState(null, '', '/');
let session = '', socket, ready = false, lastPing = 0, retryUntil = 0, retryTimer, timer, vibrateTimer;
let editing = false, chosen, controls = {}, tilt = false, tiltValue = 0, tiltCenter = null, sample, lastMotion = 0;
const touches = new Map(), clamp = (n,min,max) => Math.max(min,Math.min(max,n));
const masks = {up:1,down:2,left:4,right:8,start:16,back:32,l3:64,r3:128,lb:256,rb:512,a:4096,b:8192,x:16384,y:32768};
const buffer = new ArrayBuffer(12), data = new DataView(buffer);
function load(key, fallback) {
  try { return JSON.parse(localStorage.getItem('x3.' + key)) ?? fallback; } catch { return fallback; }
}
function save(key, value) {
  try { localStorage.setItem('x3.' + key, JSON.stringify(value)); }
  catch { toast('Ajustes válidos até fechar esta página'); }
}
let toastTime;
function toast(text) {
  $('toast').textContent = text; $('toast').hidden = false; clearTimeout(toastTime);
  toastTime = setTimeout(() => $('toast').hidden = true, 2200);
}
function welcome(title, message, code='') {
  $('game').hidden = true; $('welcome').hidden = false;
  $('title').textContent = title; $('message').textContent = message;
  $('code').textContent = code; $('code').hidden = !code; $('entry').hidden = true;
}
function closePad(text) {
  ticket = session = ''; clearTimeout(retryTimer); clearInterval(timer);
  neutral(); ready = false; vibration(0);
  if (socket) { if (socket.readyState === 1) socket.send('leave'); socket.close(); socket = null; }
  welcome('Conexão encerrada', text + ' Para entrar, peça um novo QR Code no PC.');
}
function retry() {
  ready = false; clearInterval(timer); neutral(); vibration(0);
  if (!session) { closePad('Não foi possível concluir a conexão.'); return; }
  if (!retryUntil) retryUntil = Date.now() + 15000;
  if (Date.now() >= retryUntil) { closePad('A reserva da vaga terminou.'); return; }
  welcome('Reconectando…', 'Os comandos estão soltos. Mantenha esta página aberta na mesma rede.');
  clearTimeout(retryTimer);
  if (!document.hidden) retryTimer = setTimeout(connect, 550);
}
function connect() {
  if (socket || !(session || ticket)) return;
  if (retryUntil && Date.now() >= retryUntil) { closePad('Tempo esgotado.'); return; }
  const ws = new WebSocket('wss://' + location.host + '/pad');
  socket = ws;
  const guard = setTimeout(() => { if (socket === ws && !ready) ws.close(); }, session ? 3000 : 55000);
  ws.onopen = () => {
    if (ws !== socket) return;
    ws.send(session ? 'resume:' + session : 'join:' + ticket + ':' + $('name').value.trim());
    ticket = '';
  };
  ws.onmessage = ({data:msg}) => {
    if (ws !== socket || typeof msg !== 'string') return;
    const [op, a, b, challenge] = msg.split(' ');
    if (op === 'wait') welcome('Confirme no computador', 'Compare estes seis números e clique em Autorizar na aba Celular.', a);
    if (op === 'denied' && !session) closePad('Convite expirado, recusado ou já utilizado.');
    if (op === 'revoked') closePad('O computador desconectou este controle.');
    if (op === 'ready') {
      ws.send('confirm ' + challenge);
      clearTimeout(guard); session = a; retryUntil = 0; ready = true; lastPing = performance.now();
      $('player').textContent = 'J' + b; $('ping').textContent = '— ms';
      $('welcome').hidden = true; $('game').hidden = false;
      neutral(); render(); send();
      clearInterval(timer);
      timer = setInterval(() => {
        if (socket !== ws) return;
        if (performance.now() - lastPing > 2500 || ws.bufferedAmount > 2048) { interrupt(); return; }
        send();
      }, 80);
    }
    if (op === 'ping') {
      lastPing = performance.now(); ws.send('pong ' + a);
      if (+b >= 0) {
        $('ping').textContent = b + ' ms';
        $('ping').style.color = +b <= 30 ? '#69f0c3' : +b <= 60 ? '#ffe88d' : +b <= 100 ? '#ffb363' : '#ff787e';
      }
    }
    if (op === 'rumble') vibration(+a);
  };
  ws.onclose = () => { clearTimeout(guard); if (ws === socket) { socket = null; retry(); } };
  ws.onerror = () => ws.close();
}
function interrupt() {
  neutral();
  if (!socket || !session) return;
  socket.close(); socket = null; retry();
}
function send() {
  if (ready && socket && socket.readyState === 1 && socket.bufferedAmount < 2048) socket.send(buffer);
}
function vibration(strength) {
  clearInterval(vibrateTimer);
  if (!navigator.vibrate || !$('vibrate').checked) return;
  if (!strength || !ready || document.hidden) { navigator.vibrate(0); return; }
  const pulse = () => navigator.vibrate(Math.min(100, 20 + strength * .3));
  pulse(); vibrateTimer = setInterval(pulse, 135);
}
$('name').value = load('name','');
$('join').onclick = () => {
  const name = $('name').value.trim();
  if (!/^[\p{L}\p{M}\p{Nd} ._-]{1,20}$/u.test(name)) {
    $('message').textContent = 'Use até 20 letras, números, espaços, ponto, hífen ou sublinhado.'; $('name').focus(); return;
  }
  save('name', name); welcome('Conectando…','Aguardando o computador.'); connect();
};
$('name').onkeydown = e => { if (e.key === 'Enter') $('join').click(); };
$('leave').onclick = () => closePad('Você saiu da partida.');
if (!/^[A-Za-z0-9_-]{43}$/.test(ticket)) welcome('Leia o QR Code', 'Na aba Celular do X3PLAYERBOX, gere um novo convite e escaneie com a câmera.');
const layouts = {
  xbox: 'Analógicos assimétricos e botões A, B, X e Y.',
  ps: 'Analógicos simétricos. Cruz envia A, círculo envia B, quadrado envia X e triângulo envia Y.',
  race: 'LT freia, RT acelera e A aciona o freio de mão. LB e RB trocam marchas nos jogos com esses atalhos.',
  soccer: 'Analógico esquerdo, gatilho de corrida e botões de ação ampliados.',
  fight: 'Direcional ampliado e oito comandos de ação em duas fileiras.'
};
let mode = load('layout','xbox');
if (!Object.hasOwnProperty.call(layouts, mode)) mode = 'xbox';
$('layout').value = mode;
const legends = {a:'A',b:'B',x:'X',y:'Y',lt:'LT',rt:'RT',lb:'LB',rb:'RB',l3:'L3',r3:'R3',start:'Start',back:'Back',ls:'L',rs:'R',dpad:'Direcional'};
const ps = {a:'✕',b:'○',x:'□',y:'△',lt:'L2',rt:'R2',lb:'L1',rb:'R1',start:'Start',back:'Select'};
const face = {a:'#83ee95',b:'#ff7079',x:'#62bdff',y:'#ffe25e'};
const sony = {a:'#83beff',b:'#ff858c',x:'#ff99de',y:'#62eac6'};
function preset() {
  // Relative centers, width and height in units based on the shorter screen edge.
  const p = {lt:[9,13,24,16],lb:[23,12,22,12],rt:[91,13,24,16],rb:[77,12,22,12],
    ls:[17,43,33],rs:[66,77,33],dpad:[34,77,33],l3:[12,81,13],r3:[87,85,13],
    back:[44,54,18,10],start:[56,54,18,10],a:[83,63,15],b:[92,46,15],x:[74,46,15],y:[83,30,15]};
  if (mode === 'ps') Object.assign(p,{dpad:[17,43,32],ls:[34,76,32]});
  if (mode === 'soccer') Object.assign(p,{ls:[17,47,41],rt:[90,11,32,15],rb:[73,11,24,12],
    a:[82,68,18],b:[92,49,18],x:[72,49,18],y:[82,30,18],rs:[63,80,25],r3:[92,84,11]});
  if (mode === 'race') Object.assign(p,{ls:[17,39,36],rs:[53,79,21],dpad:[34,78,24],lt:[13,79,37,25],rt:[87,78,39,29],
    lb:[28,12,27,14],rb:[72,12,27,14],l3:[8,12,12],r3:[92,12,12],back:[43,58,17,10],start:[56,58,17,10],
    a:[68,72,16],b:[90,42,13],x:[71,42,13],y:[81,31,13]});
  if (mode === 'fight') Object.assign(p,{dpad:[16,47,43],ls:[32,78,25],rs:[58,82,22],
    l3:[11,84,12],r3:[89,86,12],x:[63,36,15],y:[73,36,15],rb:[83,36,15],lb:[93,36,15],
    a:[63,57,15],b:[73,57,15],rt:[83,57,15],lt:[93,57,15],back:[40,24,17,10],start:[52,24,17,10]});
  return p;
}
function configure(c) {
  const unit = Math.min(play.clientWidth / 198, play.clientHeight / 100);
  const w = unit*c.w*c.size/100, h = unit*c.h*c.size/100;
  const x = clamp(c.x/100*play.clientWidth,w/2,play.clientWidth-w/2);
  const y = clamp(c.y/100*play.clientHeight,h/2,play.clientHeight-h/2);
  const s = c.el.style;
  s.left = x+'px'; s.top = y+'px'; s.opacity = c.opacity/100;
  s.setProperty('--w', w+'px'); s.setProperty('--h', h+'px');
  s.setProperty('--fs', Math.round((c.kind==='face' ? .48 : c.kind==='stick' || c.kind==='dpad' ? .16 : .33)*Math.min(w,h))+'px');
  s.setProperty('--accent', c.color);
}
function render() {
  keys.replaceChildren(); controls = {}; chosen = null;
  $('tips').textContent = layouts[mode]; $('wheel').hidden = mode !== 'race';
  const custom = load('pad.'+mode, {});
  for (const [id,[x,y,w,h=w]] of Object.entries(preset())) {
    const kind = id==='ls'||id==='rs'?'stick':id==='dpad'?'dpad':id==='lt'||id==='rt'?'trigger':
      face[id] || mode==='fight' && ['lb','rb'].includes(id)?'face':'pill';
    const el = document.createElement('div');
    el.className = 'key '+kind; el.dataset.id = id;
    const legend = mode==='ps' && ps[id] || legends[id];
    el.setAttribute('aria-label',legend);
    if (kind==='dpad') {
      for (const text of ['▲','▼','◀','▶']) { const i=document.createElement('i'); i.textContent=text; el.append(i); }
    } else {
      if (kind==='trigger') el.append(document.createElement('i'));
      const label = document.createElement(kind==='stick'?'i':'b');
      label.textContent = legend;
      let extra = mode==='race' && ({lt:'Freio',rt:'Acelerar',lb:'Marcha −',rb:'Marcha +'})[id];
      if (mode==='soccer' && id==='rt') extra='Correr';
      if (extra) { const sm=document.createElement('small'); sm.textContent=extra; label.append(sm); }
      el.append(label);
    }
    const pref = custom[id] || {};
    const value = (key, initial, min, max) => Number.isFinite(pref[key]) ? clamp(pref[key],min,max) : initial;
    const color = /^#[0-9a-f]{6}$/i.test(pref.color) ? pref.color : (mode==='ps'?sony:face)[id] || '#ddd6ff';
    const c = controls[id] = {id,kind,el,x:value('x',x,0,100),y:value('y',y,0,100),w,h,
      size:value('size',100,55,170),opacity:value('opacity',100,30,100),color};
    keys.append(el); configure(c);
  }
  if (editing) choose(controls.a);
}
function persist() {
  const settings = {};
  for (const {id,x,y,size,opacity,color} of Object.values(controls)) settings[id]={x,y,size,opacity,color};
  save('pad.'+mode,settings);
}
function choose(c) {
  if (chosen) chosen.el.classList.remove('chosen');
  chosen = c; c.el.classList.add('chosen'); $('chosen').textContent = legends[c.id];
  for (const key of ['size','opacity','color']) $(key).value = c[key];
}
for (const key of ['size','opacity','color']) $(key).oninput = () => {
  if (!chosen) return;
  chosen[key] = key==='color' ? $(key).value : +$(key).value;
  configure(chosen); persist();
};
function paint(c,t) {
  const active = !!t;
  c.el.classList.toggle('down',active);
  if (c.kind==='stick') c.el.firstChild.style.transform = 'translate('+(t?t.x*44:0)+'%,'+(t?-t.y*44:0)+'%)';
  if (c.kind==='trigger') c.el.firstChild.style.transform = 'scaleY('+(t?t.amount:0)+')';
  if (c.kind==='dpad') Array.from(c.el.children).forEach((el,i)=>el.classList.toggle('on',active && !!(t.mask & (1<<i))));
}
let raf = 0;
function flush() {
  if (raf) cancelAnimationFrame(raf); raf = 0;
  let mask = 0;
  new Uint8Array(buffer).fill(0);
  if (tilt && mode==='race' && !editing && sheet.hidden && performance.now()-lastMotion < 280)
    data.setInt16(4,Math.round(tiltValue*32767),true);
  for (const t of touches.values()) {
    const c = t.c;
    if (c.kind==='stick') {
      const i = c.id==='ls'?4:8;
      data.setInt16(i,Math.round(t.x*32767),true); data.setInt16(i+2,Math.round(t.y*32767),true);
    } else if (c.kind==='trigger') data.setUint8(c.id==='lt'?2:3,Math.round(t.amount*255));
    else mask |= t.mask || 0;
  }
  data.setUint16(0,mask,true); send();
}
function schedule() { if (!raf) raf = requestAnimationFrame(flush); }
function neutral() {
  for (const t of touches.values()) paint(t.c,null);
  touches.clear(); tiltValue = 0; lastMotion = -1000; flush();
}
function move(e, first) {
  const t = touches.get(e.pointerId);
  if (!t) return;
  const c=t.c;
  if (editing) {
    c.x = clamp(t.startX+(e.clientX-t.atX)*100/play.clientWidth,0,100);
    c.y = clamp(t.startY+(e.clientY-t.atY)*100/play.clientHeight,0,100);
    configure(c); return;
  }
  const r=c.el.getBoundingClientRect();
  let x=(e.clientX-r.left-r.width/2)/(r.width*.42), y=(r.top+r.height/2-e.clientY)/(r.height*.42);
  if (c.kind==='stick') {
    const len = Math.hypot(x,y), factor = len<.12?0:Math.min(1,(len-.12)/.88)/len;
    t.x=x*factor; t.y=y*factor;
  } else if (c.kind==='trigger') t.amount=clamp(1-(e.clientY-t.atY)/Math.max(r.height,52),0,1);
  else if (c.kind==='dpad') {
    const d=Math.max(.21,Math.max(Math.abs(x),Math.abs(y))*.45);
    t.mask = (x>d?8:x< -d?4:0) | (y>d?1:y< -d?2:0);
  } else t.mask = masks[c.id];
  paint(c,t);
  if (first) flush(); else schedule();
}
keys.onpointerdown = e => {
  const el=e.target.closest('.key');
  if (!ready || !el || !sheet.hidden || e.button!==0) return;
  e.preventDefault();
  const c=controls[el.dataset.id];
  if (Array.from(touches.values()).some(t=>t.c===c)) return;
  if (editing) choose(c);
  el.setPointerCapture(e.pointerId);
  touches.set(e.pointerId,{c,atX:e.clientX,atY:e.clientY,startX:c.x,startY:c.y});
  move(e,true);
  if (!editing && $('touchPulse').checked && navigator.vibrate) {
    try { navigator.vibrate(15); } catch { /* O toque continua mesmo sem retorno tátil. */ }
  }
};
keys.onpointermove = e => move(e,false);
function release(e) {
  const t=touches.get(e.pointerId); if (!t) return;
  touches.delete(e.pointerId); paint(t.c,null);
  if (editing) persist(); else flush();
}
keys.onpointerup = keys.onpointercancel = keys.onlostpointercapture = release;
play.oncontextmenu = e => e.preventDefault();
let tapAt=0;
keys.addEventListener('pointerdown',e => {
  if (!editing || e.target!==keys) return;
  if (Date.now()-tapAt < 400) $('edit').classList.toggle('above');
  tapAt=Date.now();
});
$('config').onclick = () => { neutral(); sheet.hidden=false; };
$('back').onclick = () => { neutral(); sheet.hidden=true; };
$('customize').onclick = () => {
  neutral();
  editing = true; play.classList.add('editing'); $('edit').hidden=false; sheet.hidden=true;
  choose(controls.a); toast('Arraste qualquer botão. Dois toques no fundo movem a barra.');
};
$('done').onclick = () => { neutral(); editing=false; persist(); play.classList.remove('editing'); $('edit').hidden=true; render(); };
$('layout').onchange = () => { neutral(); if (tilt) disableTilt(); mode=$('layout').value; save('layout',mode); render(); };
$('reset').onclick = () => { save('pad.'+mode,{}); render(); $('support').textContent='Layout restaurado.'; };
$('full').onclick = async () => {
  try {
    if (document.fullscreenElement) await document.exitFullscreen();
    else { await $('game').requestFullscreen(); if (screen.orientation?.lock) screen.orientation.lock('landscape').catch(()=>{}); }
  } catch { toast('Tela cheia indisponível neste navegador.'); }
};
$('touchPulse').disabled = !navigator.vibrate;
$('touchPulse').checked = !!navigator.vibrate && load('touchPulse',false);
$('touchPulse').onchange = () => {
  save('touchPulse',$('touchPulse').checked);
  navigator.vibrate($('touchPulse').checked ? 20 : 0);
};
$('latency').checked = load('latency',true);
$('ping').hidden = !$('latency').checked;
$('latency').onchange = () => {
  $('ping').hidden = !$('latency').checked;
  save('latency',$('latency').checked);
};
const travel = String(load('travel','35'));
$('travel').value = ['20','35','55'].includes(travel) ? travel : '35';
$('travel').onchange = () => { neutral(); save('travel',$('travel').value); };
$('vibrate').disabled = !navigator.vibrate;
$('vibrate').checked = !!navigator.vibrate && load('vibration',false);
if (!navigator.vibrate) $('support').textContent = 'Este navegador não oferece vibração.';
$('vibrate').onchange = () => {
  save('vibration',$('vibrate').checked);
  clearInterval(vibrateTimer); navigator.vibrate($('vibrate').checked?60:0);
};
function steering(event) {
  if (!tilt || !ready || document.hidden || mode!=='race' || !Number.isFinite(event.beta)) return;
  const angle = screen.orientation?.angle ?? window.orientation ?? 90;
  sample = event.beta * (angle===270 || angle===-90 ? -1 : 1);
  if (tiltCenter===null) tiltCenter=sample;
  lastMotion = performance.now();
  if (editing || !sheet.hidden || innerWidth < innerHeight) return;
  const delta = sample - tiltCenter;
  tiltValue = Math.abs(delta)<3 ? 0 : clamp(Math.sign(delta)*(Math.abs(delta)-3)/(Number($('travel').value)-3),-1,1);
  if (!Array.from(touches.values()).some(t=>t.c.id==='ls')) paint(controls.ls,{x:tiltValue,y:0});
  schedule();
}
function disableTilt() {
  window.removeEventListener('deviceorientation',steering);
  tilt = false; tiltCenter = sample = null; $('tilt').checked = false; neutral();
  if (controls.ls) paint(controls.ls,null);
}
$('tilt').onchange = async () => {
  if (!$('tilt').checked) { disableTilt(); return; }
  try {
    if (!window.DeviceOrientationEvent || !window.isSecureContext) throw new Error();
    if (typeof DeviceOrientationEvent.requestPermission==='function' &&
        await DeviceOrientationEvent.requestPermission()!=='granted') throw new Error();
    if (!$('tilt').checked) return;
    tilt = true; tiltCenter = sample = null;
    window.addEventListener('deviceorientation',steering);
    $('support').textContent='Segure na posição de dirigir e toque em Calibrar centro.';
    setTimeout(()=>{ if (tilt && sample==null) { disableTilt(); $('support').textContent='Sem dados do sensor. Use o analógico esquerdo.'; } },2500);
  } catch { disableTilt(); $('support').textContent='Sensor sem permissão ou incompatível. Use o analógico esquerdo.'; }
};
$('center').onclick = () => {
  if (tilt && Number.isFinite(sample)) { tiltCenter=sample; neutral(); $('support').textContent='Centro calibrado.'; }
  else $('support').textContent='Ative a inclinação e aguarde o sensor.';
};
setInterval(()=>{ if (tilt && tiltValue && performance.now()-lastMotion > 280) {
  tiltValue=0; if(controls.ls) paint(controls.ls,null); flush();
}},100);
document.addEventListener('visibilitychange',()=>{ if (document.hidden) interrupt(); else if(session && !socket) retry(); });
window.addEventListener('pagehide',interrupt);
window.addEventListener('pageshow',()=>{ if(session && !socket) retry(); });
window.addEventListener('blur',()=>{ neutral(); if (tilt) { tiltCenter=null; window.removeEventListener('deviceorientation',steering); } });
window.addEventListener('focus',()=>{ if (tilt) window.addEventListener('deviceorientation',steering); });
window.addEventListener('resize',()=>{ neutral(); Object.values(controls).forEach(configure); });
window.addEventListener('orientationchange',()=>{ tiltCenter=null; neutral(); });
})();
