(() => {
'use strict';
const $ = (s, root = document) => root.querySelector(s);
const $$ = (s, root = document) => [...root.querySelectorAll(s)];
const stage = $('#stage'), area = $('main'), dialog = $('dialog'), tip = $('#tip');
const { baseHp, cards, start, targets, apply, forecast } = Demo;
const art = {
  HERO_BRIAR:['council',1], HERO_RED:['ember',0], HERO_VOID:['academy',1],
  HERO_SPRING:['council',3], HERO_FROST:['academy',3], HERO_SUN:['khanate',3],
  R02:['ember',2], G07:['wilds',3], G23:['thicket',2], R23:['caldera',2],
  B25:['winter',3], R25:['oath',0], B23:['winter',1], G25:['solstice',0], R09:['fire',1],
};
const paths = {
  reset:'M4 4v6h6 M4 10a8.5 8.5 0 1 1 .9 6',
  expand:'M3 9V3h6 M15 3h6v6 M21 15v6h-6 M9 21H3v-6',
  shrink:'M9 3v6H3 M15 3v6h6 M3 15h6v6 M21 15h-6v6',
  help:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0 M9 9a3 3 0 1 1 5.2 2L12 13v1 M12 17v.2',
  eye:'M1 12Q12-3 23 12 12 27 1 12Z M15.6 12a3.6 3.6 0 1 1-7.2 0 3.6 3.6 0 1 1 7.2 0',
  log:'M6 3h14l-2 15q0 3-3 3H4 M6 3 4 17M15 21q-3 0-3-4H2q0 4 3 4 M9 8h7 M8 12h6',
  shift:'M3 8h18l-5-5 M21 16H3l5 5',
  hand:'M3 17 1 7l3-.8 M7 19 6 4l10-1 .1 2 M9 20l3-14 10 2.3-3 14Z M14 14l1.6-2 1 2.5-1.6 2Z',
  deck:'M2 7 12 2 22 7 12 12Z M2 12l10 5 10-5 M2 17l10 5 10-5',
  bolt:'M14 1 4 14h7l-2 9L20 9h-7Z',
  close:'M5 5 19 19M5 19 19 5', plus:'M4 12h16 M12 4v16',
  duel:'M2 2l5 1 12 14-2 2L3 7Z M14 21l7-7 M19 19l3 3 M14 7l4-4 4-1-1 5-5 4 M10 15l-5 5-2-2 5-5 M3 14l7 7 M2 22l3-3',
  up:'M12 22V2 M4 10l8-8 8 8', down:'M12 2v20 M4 14l8 8 8-8',
};
function icon(id) {
  return paths[id] ? `<svg class="ico ${id}" aria-hidden="true" viewBox="0 0 24 24"><path d="${paths[id]}"/></svg>` :
    `<svg class="sym ${id}" aria-hidden="true"><use href="#${id}"/></svg>`;
}
function picture(id) {
  const [sheet,q] = art[id];
  return `<span class="art" style="background-image:url(../assets/cards/${sheet}.png);background-position:${q%2?'99':'1'}% ${q>1?'99':'1'}%"></span>`;
}
const sequence = n => Array.from({length:n}, (_,i) => i);
const gem = icon('crystal');
const types = {hero:'承光者',unit:'随从',spell:'法术'};
const sideName = ['敌方','我方'];
const gallery = $('#gallery');
const themes = {a:'暮光王庭',b:'棱镜战术',c:'浮城绘卷',d:'暮光战术'};
const views = [...Object.keys(themes),'all'];
const initial = location.hash.slice(1);
let theme = views.includes(initial) ? initial : innerHeight>innerWidth?'all':'d';
let state, selected, preview, log, finished, resolving, battleTimer, toastTimer;
function reset() {
  clearTimeout(battleTimer);
  state = start();
  selected = '';
  resolving = preview = finished = false;
  log = [
    [0,'G07','召唤圣枝护卫','第 8 格'],
    [1,'R23','召唤火羽渡鸦','敌方基地 −1'],
    [0,'R02','召唤焰鬃斗士','第 2 格'],
  ];
  render();
}
function fit() {
  if (theme==='all') {
    for(const scene of $$('.scene',gallery)) {
      $('.stage',scene).style.setProperty('--scale',scene.clientWidth/1600);
    }
    return;
  }
  const scale = Math.min(area.clientWidth/1600, area.clientHeight/812);
  stage.style.setProperty('--scale',scale);
  stage.style.height = Math.min(area.clientHeight/scale,1020)+'px';
  tip.hidden = true;
}
function switchTheme(code) {
  theme = code;
  if (location.hash !== '#'+code) location.replace('#'+code);
  render();
}
function base(side) {
  const hp = state.hp[side], mana = state.mana[side];
  return `<div class="base side${side}">
    <button class="life" data-at="${side}:base" aria-label="${sideName[side]}基地 ${hp} / ${baseHp}">
      <span class="hp">${icon('crest')}<b>${hp}</b></span>
      <span class="health"><span class="name">${sideName[side]}基地 <small>/ ${baseHp}</small><em class="loss"></em></span>
        <span class="bar"><span style="width:${Math.max(0,hp/baseHp*100)}%"></span></span>
      </span>
    </button>
    <div class="mana" aria-label="光晶 ${mana} / 8">
      <span class="amount">${gem}<b>${mana}</b><small>/ 8</small></span>
      <span class="pips">${sequence(8).map(i=>`<i class="${mana>i?'lit':''}">${gem}</i>`).join('')}</span>
    </div>
    <div class="counts">
      <span title="手牌">${icon('hand')}<small>手牌</small>${side?state.hand.length:4}</span>
      <span title="牌库">${icon('deck')}<small>牌库</small>19</span>
      ${side?'':`<span class="shift-info">${icon('shift')}未调遣</span>`}
    </div>
  </div>`;
}
function stats(u) {
  return `<span class="stats">
    <span class="attack" aria-label="攻击 ${u.atk}">${icon('sword')}${u.atk}</span>
    ${u.armor?`<span class="armor" aria-label="护甲 ${u.armor}">${icon('shield')}${u.armor}</span>`:''}
    <span class="health-points ${u.hp<u.maxHp?'wounded':''}" aria-label="生命 ${u.hp}">${icon('heart')}${u.hp}</span>
  </span>`;
}
function skill(i,theme) {
  const u = state.rows[1][i], card = cards[u.id], s = card.active;
  const action = 'skill:'+i;
  return `<button class="skill ${card.color}" data-action="${action}" data-id="${u.id}" aria-disabled="${!targets(state,action).length || finished}">
    ${theme==='c'?picture(u.id):''}<span>${s.name}</span>
    <span class="skill-cost">${u.used?'已用':gem+s.cost}</span></button>`;
}
function slot(side,i,theme) {
  const u = state.rows[side][i], at = side+':'+i;
  if (!u) return `<button class="cell empty" data-at="${at}" aria-label="${sideName[side]}第 ${i+1} 格空位" tabindex="-1">
    ${icon('border')}${icon('flare')}${icon('plus')}</button>`;
  const c=cards[u.id], hero=!!c.active;
  return `<div class="cell ${c.kind} ${c.color}">
    <button class="unit-face" data-at="${at}" data-id="${u.id}" aria-label="${sideName[side]}第 ${i+1} 格 ${c.name} 攻击${u.atk} 护甲${u.armor} 生命${u.hp}">
      <span class="portrait">${picture(u.id)}${icon('border')}</span>
      ${hero?icon('crown'):''}
      ${u.shield?'<span class="flag">圣盾</span>':''}
      ${u.stun?'<span class="flag stun">眩晕</span>':''}
      <span class="unit-name">${c.name}</span>${stats(u)}
    </button>
    ${hero && side && theme!=='c'?skill(i,theme):''}
  </div>`;
}
function board(theme) {
  const row = side=>`<div class="row side${side}">${sequence(9).map(i=>slot(side,i,theme)).join('')}</div>`;
  return `<div class="board">${row(0)}
    <div class="axis"> ${icon('duel')}${sequence(9).map(i=>`<div class="lane"><b>${i+1}</b><span class="arrows"></span></div>`).join('')}${icon('duel')}</div>
    ${row(1)}</div>`;
}
function hand() {
  const n=state.hand.length;
  return `<div class="rack" aria-label="手牌">${state.hand.map((id,i)=>{
    const c=cards[id], action='hand:'+i, angle=i-(n-1)/2;
    return `<button class="palm ${c.color} ${c.kind}" data-id="${id}" data-action="${action}"
      style="--tilt:${angle*3.2}deg;--drop:${angle*angle*5}px"
      aria-disabled="${!targets(state,action).length || finished}">
      <span class="paper">${picture(id)}${icon('border')}
        <span class="cost">${c.cost}</span>
        ${c.quick?`<span class="quick" title="快速施法">${icon('bolt')}</span>`:''}
        <span class="card-name">${c.name}</span>
        <span class="desc">${c.text}</span>
        ${c.kind==='unit'?stats(c):`<span class="magic">${icon('flare')}</span>`}
      </span>
    </button>`;
  }).join('') || '暂无手牌'}</div>`;
}
function phase() {
  const status = finished?'战斗结束':resolving?'同时出击':selected?'选择目标':'我方行动';
  return `<div class="phase"><div class="round">${icon('wing')}<span>第 <b>4</b> 回合</span>${icon('wing')}</div>
    <strong>${status}</strong></div>`;
}
function historyList() {
  return `<ol class="history">${log.map(([s,id,action,detail])=>`<li class="side${s}">
    ${id?picture(id):icon('duel')}<div><div><b>${sideName[s]}</b>${action}</div><small>${detail}</small></div>
  </li>`).join('')}</ol>`;
}
function labelFor(action) {
  const [type,index]=action.split(':');
  if(type==='skill') return cards[state.rows[1][index].id].active.name;
  if(type==='hand') return cards[state.hand[index]].name;
  return '调遣';
}
function prompt() {
  if (finished) return '本轮演示结束';
  if (resolving) return '双方同时出击';
  if (!selected) return state.passed?'你也让过，下轮对手先动':'若对手也让过，下轮你先动';
  if (selected==='shift') return '选择可调遣的友军';
  if (selected.startsWith('move')) return '选择相邻空格';
  const options=targets(state,selected);
  if(options.includes('all')) return '强化全体友军';
  if (selected.startsWith('hand')&&cards[state.hand[selected.split(':')[1]]].kind==='unit') return '选择己方空格';
  return options.includes('0:base')?'选择单位或基地':options[0]?.startsWith('1:')?'选择受伤友军':'选择一名敌军';
}
function controls() {
  const primary = finished?'重置战局':resolving?'战斗中':selected?(targets(state,selected).includes('all')?'确认施放':'取消选择'):state.passed?'让过并战斗':'让过';
  const noShift = !state.rows[1].some((u,i)=>u&&targets(state,'move:'+i).length);
  return `<div class="controls">
    ${selected?`<div class="action-name">${labelFor(selected)}</div>`:
      `<button class="move" data-cmd="shift" ${noShift||finished?'disabled':''}>${icon('shift')}${state.shifted?'本轮已调遣':'调遣 <span>'+gem+'1</span>'}</button>`}
    <button class="pass" data-cmd="pass" ${resolving?'disabled':''}><span>${primary}</span></button>
    <div class="hint">${prompt()}</div>
  </div>`;
}
function utilities(theme) {
  const eye = `<button data-cmd="preview" aria-pressed="${preview}" title="切换战斗预判 (P)" ${finished?'disabled':''}>${icon('eye')}<span>战斗预判</span></button>`;
  if (theme==='b') return `<aside>${phase()}<div class="predictions">${eye}<div class="losses"></div></div>
    <div class="records"><button data-cmd="log">${icon('log')}行动记录 <span>›</span></button>${historyList()}</div>${controls()}</aside>`;
  return `${phase()}<div class="utility">${eye}<button data-cmd="log" title="行动记录" aria-label="行动记录">${icon('log')}</button></div>
    ${theme==='c'?`<div class="skills">${state.rows[1].map((u,i)=>u&&cards[u.id].active?skill(i,theme):'').join('')}</div>`:''}
    ${controls()}`;
}
function render() {
  tip.hidden = true;
  document.body.dataset.theme = theme;
  $$('nav button').forEach(b=>b.setAttribute('aria-pressed',b.dataset.theme===theme));
  $('#status').textContent=prompt();
  area.hidden = theme==='all';
  gallery.hidden = !area.hidden;
  if (area.hidden) {
    stage.replaceChildren();
    gallery.innerHTML = Object.entries(themes).map(([code,name])=>`
      <article class="sample" data-theme="${code}">
        <div class="scene" inert><div class="stage"></div></div>
        <button data-theme="${code}"><span><i>${code.toUpperCase()}</i>${name} ${icon('expand')}</span></button>
      </article>`).join('');
    $$('.sample').forEach(s=>renderStage($('.stage',s),s.dataset.theme));
  } else {
    gallery.replaceChildren();
    renderStage(stage,theme);
  }
  fit();
}
function renderStage(stage,theme) {
  stage.className = 'stage '+(selected?'choosing ':'')+(resolving?'resolving':'');
  stage.innerHTML = base(0)+board(theme)+base(1)+hand()+utilities(theme)+'<div class="toast" hidden></div>';
  if (selected) {
    const valid = selected==='shift' ? state.rows[1].flatMap((u,i)=>targets(state,'move:'+i).length?['1:'+i]:[]) : targets(state,selected);
    $$('[data-at]',stage).forEach(b=>{
      if (valid.includes(b.dataset.at) || (valid.includes('all') && b.dataset.at.startsWith('1:') && b.dataset.id)) {
        b.classList.add('target');
        b.tabIndex = 0;
      }
    });
    const source=selected.startsWith('move:')?`[data-at="1:${selected.split(':')[1]}"]`:`[data-action="${selected}"]`;
    $(source,stage)?.classList.add('chosen');
  }
  const ol = $('.history',stage);
  if(ol) ol.scrollTop=ol.scrollHeight;
  showForecast(null,false,stage,theme);
}

// 预判在副本上计算。伤害包含当前指向的操作和随后的战斗。
function showForecast(at, force=false, root=stage, skin=theme) {
  if (skin==='all') return;
  const stage=root, theme=skin;
  $('.landing',stage)?.remove();
  const on = (preview || force || resolving) && !finished;
  stage.classList.toggle('predict',on);
  $$('.predicted-death',stage).forEach(b=>b.classList.remove('predicted-death'));
  if (!on && theme!=='b') return;
  const next = selected && targets(state,selected).includes(at)?apply(state,selected,at):state;
  const result = forecast(next);
  const damage = result.after.hp.map((hp,s)=>state.hp[s]-hp);
  $$('.loss',stage).forEach((b,s)=>{
    b.textContent='−'+damage[s];
    if(theme==='d'){
      const remaining=Math.max(0,result.after.hp[s]);
      b.dataset.remaining='→ '+remaining;
      b.closest('.life').style.setProperty('--remaining',(remaining/state.hp[s])*100+'%');
    }
  });
  if(theme==='b') $('.losses',stage).innerHTML = sideName.map((name,s)=>`<div class="side${s}">${name}基地<b>${state.hp[s]} → ${finished?state.hp[s]:result.after.hp[s]}</b><em>−${finished?0:damage[s]}</em></div>`).join('');
  if (!on) return;
  $$('.row [data-at]',stage).forEach(b=>{
    const [s,i]=b.dataset.at.split(':');
    if (selected==='move:'+i && s==='1' && next!==state) return;
    const arriving=next.rows[s][i];
    if (!b.dataset.id && arriving) {
      b.insertAdjacentHTML('beforeend',`<span class="landing">${picture(arriving.id)}${stats(arriving)}</span>`);
    }
    if (b.dataset.id || arriving) b.classList.toggle('predicted-death',!result.after.rows[s][i]);
  });
  $$('.arrows',stage).forEach((b,i)=>{
    b.innerHTML = next.rows.map((row,s)=>{
      const unit = row[i];
      if (!unit || unit.stun || result.beforeStrike[s][i]===null) return '';
      const opposite = result.beforeStrike[1-s][i];
      return `<i class="side${s}">${icon(s?'up':'down')}${opposite?'':unit.atk}</i>`;
    }).join('');
  });
}
function toast(message) {
  if(theme==='all') return;
  const box = $('.toast');
  box.textContent = $('#status').textContent = message;
  box.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(()=>box.hidden=true,1700);
}
function choose(action) {
  if (selected===action) return cancel();
  if (action!=='shift' && !targets(state,action).length) {
    const [type,i] = action.split(':');
    const c = type==='hand'?cards[state.hand[i]]:cards[state.rows[1][i].id];
    if (type==='skill' && state.rows[1][i].used) return toast('本轮已施放该技能');
    return toast(state.mana[1]<(type==='skill'?c.active.cost:c.cost)?'光晶不足':'没有可用目标');
  }
  selected=action;
  const byKeyboard=document.activeElement?.matches('button:focus-visible');
  render();
  if(byKeyboard) $('.target',stage)?.focus();
}
function cancel() {
  selected='';
  render();
}
function act(at) {
  if(selected==='shift') return choose('move:'+at.split(':')[1]);
  const legal=targets(state,selected);
  if(legal.includes('all')) at='all';
  if (!legal.includes(at)) return;
  const [type,i]=selected.split(':'), [s,to]=at.split(':');
  const id=type==='hand'?state.hand[i]:state.rows[1][i].id;
  const target=at==='all'?'全体友军':to==='base'?sideName[s]+'基地':sideName[s]+'第 '+(Number(to)+1)+' 格';
  const name=labelFor(selected);
  log.push([1,id,type==='move'?'调遣'+cards[id].name:name,target]);
  state=apply(state,selected,at);
  const quick=cards[id].quick;
  if(!quick) log.push([0,null,'让过','等待我方行动']);
  cancel();
  const spot = at==='all'?$('.row.side1'):$(`[data-at="${at}"]`);
  spot?.classList.add('played');
  toast(name+' · '+(quick?'快速施法，继续行动':'对手已让过'));
}
function pass() {
  if(finished) return reset();
  if (selected) return targets(state,selected).includes('all')?act('all'):cancel();
  log.push([1,null,'让过',state.passed?'进入战斗':'等待对手行动']);
  if (!state.passed) log.push([0,null,'跟随让过','双方同时出击']);
  resolving=true;
  render();
  battleTimer=setTimeout(()=>{
    const result=forecast(state);
    log.push([1,null,'战斗结算',`我方基地 −${result.loss[1]}　敌方基地 −${result.loss[0]}`]);
    state=result.after;
    resolving=preview=false;
    finished=true;
    render();
    toast(`基地损失　我方 −${result.loss[1]}　敌方 −${result.loss[0]}`);
  },1300);
}
function cardInfo(id) {
  const c=cards[id];
  if (!c.active) return `<p>${c.text}</p>`;
  return `<p><b>被动 · ${c.passive.name}</b>${c.passive.text}</p><p><b>主动 · ${c.active.name}　${c.active.cost} 光晶</b>${c.active.text}</p>`;
}
function openPanel(title,content) {
  tip.hidden=true;
  dialog.innerHTML=`<button class="close-btn" data-cmd="close" aria-label="关闭">${icon('close')}</button><h2 id="heading">${title}</h2>${content}`;
  dialog.showModal();
  const list=$('.history',dialog);
  if (list) list.scrollTop=list.scrollHeight;
}
function inspect(b) {
  const id=b.dataset.id;
  if (!id) return;
  const c=cards[id], [s,i]=b.dataset.at?.split(':')||[];
  const u=state.rows[s]?.[i]||c;
  openPanel(c.name,`<div class="inspect ${c.color}">${picture(id)}
    <div class="kind">${types[c.kind]}${c.cost?'　'+c.cost+' 光晶':''}${u.atk?stats(u):''}</div>${cardInfo(id)}</div>`);
}
function help() {
  openPanel('战斗界面预览',`<div class="guide">
    <p>各方案共用「霜火」第 4 回合的示例战局，切换时保留操作。普通行动后对手自动让过，双方让过后结算本轮。</p>
    <p><b>出牌与技能</b>点选手牌或技能，再点高亮目标。随从也可以直接拖到空格。试试先用「寒星」眩晕敌军，再用「焚心烙印」攻击它。</p>
    <p><b>调遣与预判</b>拖动友军到相邻空位，每轮限一次。预判中的箭头表示攻击方向，数字表示直攻伤害，红叉表示预计阵亡。</p>
    <p><b>快捷操作</b>右键查看卡牌，选取时用右键或 Esc 取消。空格让过，P 预判，R 重置，F 全屏，数字 1–4 切换方案。</p>
  </div>`);
}
function fullView() {
  if (document.fullscreenElement) document.exitFullscreen();
  else if (document.body.classList.contains('full')) document.body.classList.remove('full');
  else {
    if(theme==='all') switchTheme('d');
    document.body.classList.add('full');
    document.documentElement.requestFullscreen?.().catch(()=>{});
  }
}
document.addEventListener('fullscreenchange',()=>document.body.classList.toggle('full',!!document.fullscreenElement));
const commands={
  expand:fullView, help, reset:()=>{reset();toast('战局已重置')}, close:()=>dialog.close(),
  log:()=>openPanel('行动记录 · 第 4 回合',historyList()), pass, shift:()=>choose('shift'),
  preview:()=>{
    if(finished) return;
    preview=!preview;
    if(theme==='all') return render();
    $('[data-cmd=preview]').setAttribute('aria-pressed',preview);
    showForecast();
  }
};
function click(b) {
  if (b.dataset.theme) return switchTheme(b.dataset.theme);
  const {cmd,action,at,id} = b.dataset;
  if(cmd && (!resolving || !stage.contains(b))) return commands[cmd]();
  if(resolving) return;
  if(finished) return inspect(b);
  if(action) return choose(action);
  if(at && b.classList.contains('target')) return act(at);
  if(selected) return cancel();
  if(id) inspect(b);
}
function hover(b) {
  if (resolving || dialog.open) return;
  const {id,at,cmd}=b.dataset;
  if (selected && b.classList.contains('target')) {
    showForecast(targets(state,selected).includes('all')?'all':at,true);
  } else if(cmd==='pass'&&!selected) showForecast(null,true);
  else if(id && !selected && !b.classList.contains('palm')) {
    tip.innerHTML=`<strong>${cards[id].name} · ${types[cards[id].kind]}</strong>${cardInfo(id)}`;
    tip.hidden=false;
    const r=b.getBoundingClientRect();
    const x=r.left>tip.offsetWidth+20 ? r.left-tip.offsetWidth-14:r.right+14;
    tip.style.left=Math.max(5,Math.min(innerWidth-tip.offsetWidth-5,x))+'px';
    tip.style.top=Math.max(6,Math.min(innerHeight-tip.offsetHeight-8,r.top))+'px';
  }
}
function leave() {
  tip.hidden=true;
  if(!resolving) showForecast();
}
let drag=null, ignoreClick=false;
stage.addEventListener('pointerdown',e=>{
  if (e.button!==0 || selected || resolving || finished) return;
  const b=e.target.closest('button[data-id]');
  if(!b) return;
  const action=b.dataset.action || (b.dataset.at.startsWith('1:')?'move:'+b.dataset.at.slice(2):'');
  if(!action||action.startsWith('skill')||!targets(state,action).length) return;
  drag={action,x:e.clientX,y:e.clientY,id:b.dataset.id,pointer:e.pointerId};
});
document.addEventListener('pointermove',e=>{
  if (!drag||e.pointerId!==drag.pointer) return;
  if (!drag.ghost) {
    if(Math.hypot(e.clientX-drag.x,e.clientY-drag.y)<7) return;
    choose(drag.action);
    drag.ghost=document.createElement('div');
    drag.ghost.className='ghost';
    drag.ghost.innerHTML=picture(drag.id);
    document.body.append(drag.ghost);
  }
  drag.ghost.style.left=e.clientX+'px';
  drag.ghost.style.top=e.clientY+'px';
  const b=document.elementFromPoint(e.clientX,e.clientY)?.closest('.target');
  if (drag.over===b) return;
  drag.over?.classList.remove('over');
  drag.over=b;
  b?.classList.add('over');
  b?hover(b):leave();
});
function stopDrag(e) {
  if(!drag) return;
  const ghost=drag.ghost;
  drag=null;
  if (!ghost) return;
  ghost.remove();
  ignoreClick=true;
  setTimeout(()=>ignoreClick=false,0);
  const b=e?.type==='pointerup' && document.elementFromPoint(e.clientX,e.clientY)?.closest('.target');
  b?act(b.dataset.at):cancel();
}
document.addEventListener('pointerup',stopDrag);
document.addEventListener('pointercancel',stopDrag);
window.addEventListener('blur',()=>{stopDrag();leave()});
document.addEventListener('click',e=>{
  if (ignoreClick) return;
  const b=e.target.closest('button');
  if(b) click(b);
  else if (e.target===dialog) dialog.close();
  else if (stage.contains(e.target)&&selected) cancel();
});
stage.addEventListener('contextmenu',e=>{
  e.preventDefault();
  const b=e.target.closest('[data-id]');
  if(selected) cancel();
  else if(b) inspect(b);
});
for(const [enter,exit] of [['pointerover','pointerout'],['focusin','focusout']]) {
  stage.addEventListener(enter,e=>{
    const b=e.target.closest('button');
    if (b && !drag && e.pointerType!=='touch' && !b.contains(e.relatedTarget)) hover(b);
  });
  stage.addEventListener(exit,e=>{
    const b=e.target.closest('button');
    if (b && !drag && !b.contains(e.relatedTarget)) leave();
  });
}
document.addEventListener('keydown',e=>{
  if (dialog.open || e.altKey || e.ctrlKey || e.metaKey || e.repeat) return;
  const key=e.key.toLowerCase();
  if (drag) { if(key==='escape') stopDrag(); return; }
  if (/^[1-4]$/.test(key)) return switchTheme(views[Number(key)-1]);
  if (key==='f') return fullView();
  if (key==='escape') {
    if(selected) cancel();
    else if(document.body.classList.contains('full')) fullView();
  }
  if(key==='?') help();
  if(key==='r') commands.reset();
  if(resolving) return;
  if(key==='p') commands.preview();
  if(key===' ' && theme!=='all' && !selected && !finished) {
    e.preventDefault();
    pass();
  }
});
$$('.tools button').forEach(b=>b.innerHTML=icon(b.dataset.cmd)+(b.dataset.cmd==='reset'?'<span>重置战局</span>':''));
$('.leave').innerHTML=icon('shrink');
window.addEventListener('hashchange',()=>{
  const code=location.hash.slice(1);
  if (views.includes(code)&&theme!==code) switchTheme(code);
});
new ResizeObserver(fit).observe(area);
new ResizeObserver(fit).observe(gallery);
reset();
})();
