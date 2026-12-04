function send(action,values={}){window.chrome.webview.postMessage({action,values});}
function showError(message){const error=document.getElementById('error');error.textContent=message;error.hidden=false;}
function formValues(id){const form=document.getElementById(id);const values={};for(const field of form.elements){if(field.name)values[field.name]=field.type==='checkbox'?field.checked:field.value;}return values;}
document.addEventListener('click',event=>{const button=event.target.closest('[data-action]');if(button)send(button.dataset.action,button.dataset.form?formValues(button.dataset.form):{});});
document.addEventListener('keydown',event=>{if(event.key==='Escape')send('close');});
new ResizeObserver(()=>{const height=['header','main','footer'].reduce((sum,tag)=>sum+document.querySelector(tag).getBoundingClientRect().height,0);window.chrome.webview.postMessage({action:'resize',height:Math.ceil(height)});}).observe(document.body);


// Move existing cells, preserving edited inputs, event handlers and translated text.
window.tableLayouts={
  table:null,defaults:[],layouts:{},language:'',originalIds:[],dragged:null,
  initialize(layouts){
    this.table=document.querySelector('table');if(!this.table)return;
    this.layouts=layouts;this.language=document.documentElement.lang;
    const headings=[...this.table.tHead.rows[0].cells];
    this.originalIds=headings.map((cell,index)=>cell.dataset.columnId||cell.dataset.l10n||'action-'+index);
    for(const row of this.table.rows)this.prepareRow(row);
    this.defaults=this.originalIds.map(id=>({id,width:null}));
    for(const heading of headings){
      // Keep the resize grip outside the text node replaced by localization.
      if(heading.dataset.l10n){const label=document.createElement('span');label.dataset.l10n=heading.dataset.l10n;label.textContent=heading.textContent;delete heading.dataset.l10n;heading.replaceChildren(label);}
      heading.draggable=true;
      heading.addEventListener('dragstart',event=>{this.dragged=heading;event.dataTransfer.setData('text/plain',heading.dataset.columnId);});
      heading.addEventListener('dragover',event=>event.preventDefault());
      heading.addEventListener('drop',event=>{event.preventDefault();if(!this.dragged||this.dragged===heading)return;
        const ids=[...this.table.tHead.rows[0].cells].map(cell=>cell.dataset.columnId);
        const id=this.dragged.dataset.columnId;ids.splice(ids.indexOf(id),1);ids.splice(ids.indexOf(heading.dataset.columnId),0,id);
        this.reorder(ids);this.dragged.dataset.suppressClick='yes';const dragged=this.dragged;setTimeout(()=>delete dragged.dataset.suppressClick,100);this.dragged=null;this.save();});
      heading.addEventListener('dragend',()=>this.dragged=null);
      const grip=document.createElement('span');grip.className='column-grip';grip.draggable=false;heading.append(grip);
      grip.addEventListener('click',event=>event.stopPropagation());
      grip.addEventListener('pointerdown',event=>{event.preventDefault();event.stopPropagation();
        const start=event.clientX,width=heading.getBoundingClientRect().width,rtl=document.documentElement.dir==='rtl';
        const sizes=[...this.table.tHead.rows[0].cells].map(cell=>({id:cell.dataset.columnId,width:cell.getBoundingClientRect().width}));
        const move=e=>{const value=sizes.find(cell=>cell.id===heading.dataset.columnId);value.width=Math.max(48,Math.min(1600,width+(e.clientX-start)*(rtl?-1:1)));this.setWidths(sizes);};
        const up=()=>{window.removeEventListener('pointermove',move);window.removeEventListener('pointerup',up);window.removeEventListener('pointercancel',up);this.save();};
        window.addEventListener('pointermove',move);window.addEventListener('pointerup',up);window.addEventListener('pointercancel',up);
      });
    }
    this.restore();
    new MutationObserver(()=>{const next=document.documentElement.lang;if(next!==this.language){this.language=next;this.restore();}}).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
  },
  prepareRow(row){if(!this.table)return;[...row.cells].forEach((cell,index)=>{if(!cell.dataset.columnId)cell.dataset.columnId=this.originalIds[index];});},
  reorder(ids){
    const focused=document.activeElement,start=focused?.selectionStart,end=focused?.selectionEnd;
    for(const row of this.table.rows){
      const cells=new Map([...row.cells].map(cell=>[cell.dataset.columnId,cell]));
      if(ids.every((id,index)=>row.cells[index]?.dataset.columnId===id))continue;
      for(const id of ids)if(cells.has(id))row.append(cells.get(id));
    }
    if(focused&&document.activeElement!==focused){focused.focus({preventScroll:true});if(start!=null)focused.setSelectionRange(start,end);}
  },
  setWidths(layout){
    this.table.querySelector('colgroup')?.remove();
    const group=document.createElement('colgroup');let total=0;
    for(const heading of this.table.tHead.rows[0].cells){
      const value=layout.find(cell=>cell.id===heading.dataset.columnId)?.width;
      if(!Number.isFinite(value)||value<48||value>1600)return;
      const column=document.createElement('col');column.style.width=value+'px';group.append(column);total+=value;
    }
    this.table.prepend(group);this.table.style.tableLayout='fixed';this.table.style.width=total+'px';
  },
  restore(){
    if(!this.table)return;
    const saved=Array.isArray(this.layouts[this.language])?this.layouts[this.language]:[];
    const valid=saved.filter(cell=>cell&&this.originalIds.includes(cell.id));
    const ids=[...new Set([...valid.map(cell=>cell.id),...this.originalIds])];
    this.reorder(ids);
    this.table.querySelector('colgroup')?.remove();this.table.style.tableLayout='';this.table.style.width='';
    if(valid.length===this.originalIds.length)this.setWidths(valid);
  },
  save(){
    const layout=[...this.table.tHead.rows[0].cells].map(cell=>({id:cell.dataset.columnId,width:Math.max(48,Math.min(1600,cell.getBoundingClientRect().width))}));
    this.layouts[this.language]=layout;send('column-layout',{language:this.language,layout});
  }
};
