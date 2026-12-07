const stage = document.getElementById('stage');
const canvas = document.getElementById('site');
const ctx = canvas.getContext('2d');
const board = document.getElementById('suspended');
const form = document.getElementById('login-form');
const password = document.getElementById('Password');
const toggle = document.getElementById('toggle');
const startWithAnimation = stage.dataset.animate === 'true';
const nightScene = document.documentElement.dataset.bsTheme === 'dark';
const W = 1100;
const H = 620;
const ground = 475;
const duration = 4750;
let frame = 0;
let elapsed = duration;
let started = null;
let running = false;
let pressedPointer = null;
let width = 0, height = 0, pixelRatio = 1;

const clamp = value => Math.max(0, Math.min(1, value));
const curve = value => {
  const t = clamp(value);
  return t * t * (3 - 2 * t);
};
const phase = (time, from, to) => curve((time - from) / (to - from));
const mix = (a, b, fraction) => a + (b - a) * fraction;

function rectangle(x, y, w, h, color) {
  ctx.fillStyle = color;
  ctx.fillRect(x, y, w, h);
}
function ellipse(x, y, rx, ry, color) {
  ctx.beginPath();
  ctx.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
  ctx.fillStyle = color;
  ctx.fill();
}
function segment(x, y, toX, toY, color, width = 1) {
  ctx.beginPath();
  ctx.moveTo(x, y);
  ctx.lineTo(toX, toY);
  ctx.strokeStyle = color;
  ctx.lineWidth = width;
  ctx.stroke();
}
function polygon(points, color) {
  ctx.beginPath();
  ctx.moveTo(...points[0]);
  points.slice(1).forEach(point => ctx.lineTo(...point));
  ctx.closePath();
  ctx.fillStyle = color;
  ctx.fill();
}
function tower(x, top, length, lean, time) {
  const yellow = '#b88937';
  const tilt = Math.sin(time / 2300 + x) * 8 + lean;
  ctx.save();
  ctx.globalAlpha = .78;
  segment(x, top, x, ground, '#795f43', 10);
  segment(x, top, x, ground, yellow, 6);
  for (let y = top + 5; y < ground - 8; y += 15) {
    segment(x - 4, y, x + 4, y + 9, '#614d3c', 1);
  }
  segment(x - 50, top + 5, x + length, top + tilt, '#4d5046', 3);
  segment(x - 50, top + 5, x + 34, top + 7, '#ba6541', 4);
  const cableX = x + length * .39;
  const cableTop = mix(top + 5, top + tilt, (50 + length * .39) / (50 + length));
  segment(cableX, cableTop, cableX, cableTop + 46, '#5a574b', 1.2);
  rectangle(cableX - 6, cableTop + 45, 11, 10, '#a67647');
  ctx.restore();
}
function building(x, w, h, tone, columns, offset) {
  const y = ground - h;
  rectangle(x, y, w, h, nightScene ? '#394858' : tone);
  polygon([[x+w,y],[x+w+13,y+9],[x+w+13,ground],[x+w,ground]], nightScene ? '#303c49' : '#a3a199');
  rectangle(x - 2, y, w + 5, 4, nightScene ? '#344354' : '#9d9e9a');
  for (let bx = x + 8, i=0; i < columns; i++, bx += (w-14)/columns) {
    for (let by = y + 19 + offset; by < ground - 22; by += 28) {
      rectangle(bx, by, 11, 16, nightScene ? '#53687d' : '#7299bb');
      rectangle(bx+2, by+1, 3, 14, nightScene ? '#708497' : '#98bbda');
      segment(bx, by+8, bx+11, by+8, nightScene ? '#778899' : '#a6bed6');
    }
  }
}
function barricade(x) {
  rectangle(x, ground - 19, 39, 13, '#eab789');
  for (let j=0; j<3; j++) rectangle(x + 3 + j*12, ground - 17, 5, 9, '#c87543');
  rectangle(x+4, ground-6, 4, 6, '#776859');
  rectangle(x+31, ground-6, 4, 6, '#776859');
}
function backdrop(time) {
  const sky = ctx.createLinearGradient(0,0,0,ground);
  sky.addColorStop(0, nightScene ? '#101d2c' : '#70b2e7');
  sky.addColorStop(.56, nightScene ? '#233b52' : '#b3d6ef');
  sky.addColorStop(1, nightScene ? '#4a4a55' : '#f1dec0');
  rectangle(0,0,W,ground,sky);
  const glow = ctx.createRadialGradient(935,79,14,935,79,67);
  glow.addColorStop(0, nightScene ? '#d8e5f0' : '#fff4ba');
  glow.addColorStop(.42, nightScene ? '#a6bce078' : '#f9d67b');
  glow.addColorStop(1, nightScene ? '#a6bce000' : '#f9d67b00');
  ellipse(935,79,67,67,glow);
  ellipse(935,79,28,28, nightScene ? '#e5eef5' : '#fff1a3');
  const drift = time / 390;
  ellipse(236+drift,100,74,8,nightScene ? '#64799360' : '#ffffffd4');
  ellipse(264+drift,98,41,11,nightScene ? '#657c9760' : '#ffffffbb');
  ellipse(802+drift,156,66,9,nightScene ? '#7488a065' : '#ffffffdc');
  ellipse(1032+drift,117,49,7,nightScene ? '#64748c68' : '#fffef2c7');
  building(-25,160,267,'#afb7bc',7,3);
  building(204,154,337,'#aeb7be',6,0);
  building(378,126,214,'#b9bdba',5,0);
  building(538,161,302,'#b1b7ba',7,2);
  building(739,122,199,'#afb8bc',5,1);
  building(968,157,182,'#bdbfba',7,0);
  tower(238,132,269,17,time);
  tower(620,167,340,-8,time);
  segment(0,ground-9,W,ground-9,'#b9a484',2.5);
  for(let x=15;x<W;x+=52) segment(x,ground-24,x,ground,'#bba684',2.3);
  rectangle(76,ground-14,28,12,'#a77f52');
  rectangle(89,ground-22,17,9,'#cf9a59');
  for(const x of [12,154,474,774,900,1016]) barricade(x);
  const earth = ctx.createLinearGradient(0,ground,0,H);
  earth.addColorStop(0, nightScene ? '#494b4e' : '#938773');
  earth.addColorStop(1, nightScene ? '#2a2d34' : '#6a5b4d');
  rectangle(0,ground,W,H-ground,earth);
  for(let i=0;i<28;i++){
    const x=(i*71)%W;
    const y=ground+7+(i*37)%(H-ground-7);
    segment(x,y,x+23+(i%6)*4,y,'#dfc2a42b',1);
  }
  polygon([[563,486],[700,486],[729,503],[535,503]],'#b2a079');
  segment(544,500,717,500, nightScene ? '#98835a' : '#e7bc67',2);
}
function crawler(x, tipX, tipY, progress) {
  const pivotX = x + 58;
  const pivotY = ground - 47;
  const armTipY = tipY;
  ellipse(x+44,ground+2,69,8,'#40383248');
  ctx.beginPath();
  if (typeof ctx.roundRect === 'function') {
    ctx.roundRect(x - 8, ground - 21, 111, 22, 9);
  } else {
    ctx.rect(x - 8, ground - 21, 111, 22);
  }
  ctx.fillStyle='#403c36';ctx.fill();
  for(let i=0;i<9;i++) {
    const rotation = progress * 42;
    const cx=x+2+(i*12+rotation)%105;
    segment(cx,ground-19,cx+3,ground-15,'#827b6a',2);
  }
  for(const offset of [4,23,44,65,86]) ellipse(x+offset,ground-10,7,7,'#746b59');
  rectangle(x,ground-37,96,15,'#b38329');
  rectangle(x+4,ground-46,52,11,'#e1b545');
  polygon([[x+63,ground-36],[x+63,ground-60],[x+82,ground-60],[x+91,ground-50],[x+91,ground-36]],'#ebba43');
  polygon([[x+68,ground-40],[x+68,ground-55],[x+79,ground-55],[x+86,ground-49],[x+86,ground-40]],'#4f6774');
  segment(x-6,ground-27,x+98,ground-27,'#795a2d',2);
  segment(pivotX,pivotY,tipX,armTipY,'#624925',13);
  segment(pivotX,pivotY,tipX,armTipY,'#eabb52',9);
  segment(mix(pivotX,tipX,.52),mix(pivotY,armTipY,.52),tipX,armTipY,'#f6d47e',5);
  segment(x+32,ground-36,mix(pivotX,tipX,.51),mix(pivotY,armTipY,.51),'#a7824e',3.5);
  ellipse(pivotX,pivotY,6,6,'#79582e');
  ellipse(tipX,armTipY,6,6,'#716043');
}
function render(time) {
  const driving = phase(time,0,1850);
  const extending = phase(time,1220,2450);
  const hoisting = phase(time,2530,duration);
  const visibility = phase(time,2490,2780);
  const mobile = width <= 650;
  const boardX = mobile ? W*.53 : W*.60;
  const openingTop = mobile ? Math.max(130, height*.30) : height*.34;
  const restingTop = Math.max(120, Math.min(openingTop, height - board.offsetHeight - 25));
  const startTop = height * (ground/H - .02);
  const top = mix(startTop, restingTop, hoisting);
  const boardTopY = top / height * H;
  const x = mix(35, boardX-225, driving);
  const tipX = mix(x+176,boardX,extending);
  const tipY = mix(256, mobile ? 101 : 126, extending);
  const hookTargetY = mix(tipY+37,boardTopY+4,phase(time,1930,2490));
  if (ctx) {
    ctx.setTransform(pixelRatio*width/W,0,0,pixelRatio*height/H,0,0);
    backdrop(time);
    if (visibility > 0) {
      ellipse(boardX,ground+15,129*visibility,7+7*hoisting,'#2c211b2d');
    }
    crawler(x, tipX, tipY, driving);
    segment(tipX,tipY,tipX,hookTargetY,'#423c35',2);
    ctx.beginPath();
    ctx.arc(tipX+3,hookTargetY+1,5,-Math.PI*.85,Math.PI*.5,true);
    ctx.strokeStyle='#423c35';ctx.lineWidth=2.4;ctx.stroke();
  }
  board.style.setProperty('--x', (boardX/W*width) + 'px');
  board.style.setProperty('--y', top + 'px');
  board.style.setProperty('--tilt', (63 * (1-hoisting)) + 'deg');
  board.style.setProperty('--scale', String(mix(.77,1,hoisting)));
  board.style.setProperty('--opacity', String(visibility));
  board.style.pointerEvents = visibility < .9 ? 'none' : '';
}
function measure() {
  width = stage.clientWidth;
  height = stage.clientHeight;
  pixelRatio = Math.min(window.devicePixelRatio || 1, 2);
  canvas.width = Math.round(width*pixelRatio);
  canvas.height = Math.round(height*pixelRatio);
  render(elapsed);
}
function finish() {
  cancelAnimationFrame(frame);
  running = false;
  pressedPointer = null;
  elapsed = duration;
  render(elapsed);
}
function step(now) {
  started ??= now;
  elapsed = Math.min(now - started, duration);
  if (elapsed >= duration) { finish(); return; }
  render(elapsed);
  frame = requestAnimationFrame(step);
}
function play() {
  if (!ctx) {
    finish();
    return;
  }
  cancelAnimationFrame(frame);
  elapsed = 0;
  started = null;
  running = true;
  render(elapsed);
  frame = requestAnimationFrame(step);
}
window.addEventListener('resize',measure);
window.addEventListener('pageshow', event => {
  if (event.persisted && startWithAnimation) {
    play();
  }
});
// Hold the current frame until the browser finishes the pointer activation.
form.addEventListener('pointerdown', event => {
  if (!running || !event.isPrimary || event.button !== 0) return;
  pressedPointer = event.pointerId;
  cancelAnimationFrame(frame);
});
function releasePointer(event) {
  if (event.pointerId !== pressedPointer) return;
  pressedPointer = null;
  frame = requestAnimationFrame(finish);
}
window.addEventListener('pointerup', releasePointer);
window.addEventListener('pointercancel', releasePointer);
window.addEventListener('blur', () => {
  if (pressedPointer !== null) finish();
});
document.addEventListener('keydown', event => {
  if (running && (event.key === 'Tab' || form.contains(event.target))) {
    finish();
  }
});
toggle.addEventListener('click',()=>{
  password.type = password.type === 'password' ? 'text' : 'password';
  const isVisible = password.type === 'text';
  toggle.textContent = isVisible ? toggle.dataset.hide : toggle.dataset.show;
  toggle.setAttribute('aria-label', isVisible ? toggle.dataset.hideLabel : toggle.dataset.showLabel);
});
toggle.hidden = false;
measure();
if (startWithAnimation) {
  play();
}
