// Keep text and stroke widths in logical pixels as the inspector resizes.
const rgba=([r,g,b,a=1])=>`rgba(${r*255},${g*255},${b*255},${a})`;
function svg(name,attrs){
  const node=document.createElementNS('http://www.w3.org/2000/svg',name);
  for(const [key,value] of Object.entries(attrs))node.setAttribute(key,value);
  return node;
}

export function renderDrawing(box,{bounds,ops}){
  const [x,y,width,height]=bounds;
  if(!(width>0&&height>0)){box.replaceChildren();return;}
  const image=svg('svg',{viewBox:bounds.join(' '),preserveAspectRatio:'none',width:'100%',height});
  image.style.display='block';
  for(const op of ops){
    const color=op.color?rgba(op.color):'currentColor';
    if(op.kind==='line'){
      image.append(svg('polyline',{points:op.points.map(p=>p.join(',')).join(' '),
        fill:'none',stroke:color,'stroke-width':op.width,'stroke-linejoin':'round','vector-effect':'non-scaling-stroke'}));
    }else if(op.kind==='rect'){
      const [x,y,width,height]=op.rect;
      image.append(svg('rect',{x,y,width,height,fill:color}));
    }
  }
  box.replaceChildren(image);
  box.style.position='relative';
  box.style.height=height+'px';
  for(const op of ops.filter(op=>op.kind==='text')){
    const [left,top,w,h]=op.rect;
    const label=document.createElement('span');
    label.textContent=op.text;
    const anchor=op.alignment??3;
    Object.assign(label.style,{
      position:'absolute',left:(left-x)/width*100+'%',top:top-y+'px',width:w/width*100+'%',height:h+'px',
      overflow:'hidden',whiteSpace:'nowrap',display:'flex',alignItems:['start','center','end'][Math.floor(anchor/3)],
      justifyContent:['start','center','end'][anchor%3],color:op.color?rgba(op.color):'inherit',
      fontSize:op.fontSize?op.fontSize+'px':/mini/i.test(op.style)?'10px':'inherit',
      fontWeight:(op.fontStyle&1)||/bold/i.test(op.style)?'bold':'normal'
    });
    box.append(label);
  }
}
