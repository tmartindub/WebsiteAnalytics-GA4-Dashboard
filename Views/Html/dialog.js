function send(action,values={}){window.chrome.webview.postMessage({action,values});}
function showError(message){const error=document.getElementById('error');error.textContent=message;error.hidden=false;}
function formValues(id){const form=document.getElementById(id);const values={};for(const field of form.elements){if(field.name)values[field.name]=field.type==='checkbox'?field.checked:field.value;}return values;}
document.addEventListener('click',event=>{const button=event.target.closest('[data-action]');if(button)send(button.dataset.action,button.dataset.form?formValues(button.dataset.form):{});});
document.addEventListener('keydown',event=>{if(event.key==='Escape')send('close');});
new ResizeObserver(()=>{const height=['header','main','footer'].reduce((sum,tag)=>sum+document.querySelector(tag).getBoundingClientRect().height,0);window.chrome.webview.postMessage({action:'resize',height:Math.ceil(height)});}).observe(document.body);
