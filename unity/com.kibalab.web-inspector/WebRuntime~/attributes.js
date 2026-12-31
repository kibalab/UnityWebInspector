// Keep the order of the first member of each group, including loose fields
// before and after the tabs. Reevaluate visibility against live values.
export function drawAttributes(gui, inspector) {
  const target=gui.target;
  const shown=entry=>(!entry.showIf||!!target[entry.showIf])&&!(entry.hideIf&&target[entry.hideIf]);
  const entries=[...inspector.fields,...(inspector.buttons??[])].filter(shown);
  const tabs=[...new Set(entries.map(e=>e.tab).filter(Boolean))];
  const current=tabs.includes(gui.activeTab)?gui.activeTab:tabs[0];
  const boxes=new Set();
  let started=false;
  for(const entry of entries) {
    if(entry.tab) {
      if(started)continue;
      started=true;
      gui.push('tabs','',{key:'tabs',options:tabs,value:tabs.indexOf(current),
        set:i=>{gui.activeTab=tabs[i];}});
      for(const item of entries)if(item.tab===current)draw(item);
    }else draw(entry);
  }

  function draw(item) {
    if(!item.box)return control(item);
    const key=JSON.stringify([item.tab,item.box]);
    if(boxes.has(key))return;
    boxes.add(key);
    gui.push('begin',item.box,{key,style:'attribute-box'});
    for(const member of entries)if(member.tab===item.tab&&member.box===item.box)control(member);
    gui.push('end','');
  }

  function control(item) {
    const disabled=!!(item.readOnly||item.disableIf&&target[item.disableIf]||item.enableIf&&!target[item.enableIf]);
    if(item.method!=null) {
      gui.push('button',item.label,{key:'method.'+item.method,disabled,style:'attribute',
        set:()=>gui.r.vm.call(item.method,target)});
      return;
    }
    const p=gui.find(item.name);
    if(!p||p.meta.hidden)return;
    const limits=item.progress??item;
    p.meta={...p.meta,readOnly:p.meta.readOnly||disabled,
      min:limits.min??p.meta.min,max:limits.max??p.meta.max};
    gui.property(p,item.label);
    const row=gui.list.at(-1);
    if(item.progress&&row?.kind==='slider'&&row.key===p.path){
      row.kind='progress';
      row.color=item.progress.color;
    }
  }
}
