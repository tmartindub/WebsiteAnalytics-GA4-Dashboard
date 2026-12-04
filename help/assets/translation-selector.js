(() => {
  'use strict';

  const wrapper = document.querySelector('.gtranslate_wrapper');
  if (!wrapper) return;

  const aliases = { iw: 'he', jw: 'jv', tl: 'fil' };
  const englishOverrides = { 'zh-CN': 'Chinese, Simplified', 'zh-TW': 'Chinese, Traditional' };
  const englishNames = typeof Intl.DisplayNames === 'function'
    ? new Intl.DisplayNames(['en'], { type: 'language' })
    : null;

  function englishName(code) {
    if (englishOverrides[code]) return englishOverrides[code];
    try {
      return englishNames?.of(aliases[code] || code) || code;
    } catch {
      return code;
    }
  }

  function updateLanguageList() {
    wrapper.querySelectorAll('.gt_options').forEach(list => {
      const links = [...list.children].filter(item => item.matches('a[data-gt-lang]'));

      links.forEach(link => {
        if (link.dataset.bilingualLabel) return;

        const english = englishName(link.dataset.gtLang);
        const native = link.textContent.trim();
        const label = native && native.toLocaleLowerCase('en') !== english.toLocaleLowerCase('en')
          ? `${english} (${native})`
          : english;
        const flag = link.querySelector('img');

        link.dataset.bilingualLabel = label;
        link.setAttribute('aria-label', label);
        link.replaceChildren(...(flag ? [flag] : []), document.createTextNode(label));
      });

      const sorted = [...links].sort((first, second) =>
        first.dataset.bilingualLabel.localeCompare(second.dataset.bilingualLabel, 'en'));
      if (sorted.some((link, index) => link !== links[index])) list.append(...sorted);
    });
  }

  new MutationObserver(updateLanguageList).observe(wrapper, { childList: true, subtree: true });
  updateLanguageList();
})();

// The app serves its public manual on loopback so GTranslate cookies work.
// Reload from the original English when the desktop choice changes, avoiding
// translation of text that another language has already translated.
(() => {
  'use strict';
  if(location.protocol!=='http:' || location.hostname!=='127.0.0.1')return;
  const aliases={fil:'tl',he:'iw','pt-BR':'pt','zh-Hans':'zh-CN','zh-Hant':'zh-TW'};
  const parameters=new URLSearchParams(location.search);
  const appLanguage=parameters.get('lang')||'en';
  const helpLanguage=parameters.get('helpLang')||appLanguage;
  const providerLanguage=aliases[helpLanguage]||helpLanguage;
  // This preference belongs only to this loopback Help origin. Starting clean
  // prevents the provider restoring a stale target over the original English.
  try{localStorage.removeItem('__GT_TRANSLATE_LANGS');}catch{}
  document.documentElement.dataset.helpLanguage=helpLanguage;
  document.documentElement.dataset.appLanguage=appLanguage;
  document.documentElement.dir=['ar','fa','he','ps','ur'].includes(helpLanguage)?'rtl':'ltr';
  document.cookie='googtrans=/en/'+providerLanguage+';path=/;SameSite=Lax';
  let requested=false,attempts=0,automaticChoice=false;
  document.addEventListener('click',event=>{
    const choice=event.target.closest('.gtranslate_wrapper a[data-gt-lang]');
    if(!choice || automaticChoice)return;
    event.preventDefault();event.stopImmediatePropagation();
    const selected=Object.keys(aliases).find(code=>aliases[code]===choice.dataset.gtLang)||choice.dataset.gtLang;
    const destination=new URL(location.href);
    destination.searchParams.set('helpLang',selected);
    location.replace(destination.href);
  },true);
  const translator=setInterval(()=>{
    attempts++;
    const wrapper=document.querySelector('.gtranslate_wrapper');
    const choice=wrapper?.querySelector('a[data-gt-lang="'+providerLanguage+'"]');
    if(!requested && choice && typeof window.doGTranslate==='function'){
      // Use the widget's own handler: it updates the flag, code and hidden
      // current option as well as translating. Translation alone does not.
      choice.querySelectorAll('img:not([src])').forEach(image=>image.setAttribute('src',image.dataset.gtLazySrc));
      if(providerLanguage!=='en'){
        automaticChoice=true;choice.click();automaticChoice=false;
        const flag=wrapper.querySelector('.gt-selected img');if(flag)flag.alt=providerLanguage;
      }
      requested=true;
    }
    if((requested && providerLanguage==='en') || document.documentElement.classList.contains('translated-ltr') || document.documentElement.classList.contains('translated-rtl') || attempts>=150)clearInterval(translator);
  },200);
  let polling=false;
  setInterval(async()=>{
    if(polling)return;polling=true;
    try{
      const response=await fetch('/language.json',{cache:'no-store'});
      if(!response.ok)return;
      const current=await response.json();
      if(current.language && current.language!==appLanguage){
        const destination=new URL(location.href);destination.searchParams.set('lang',current.language);destination.searchParams.delete('helpLang');location.replace(destination.href);
      }
    }catch{/* Keep the open manual readable when the desktop app closes. */}
    finally{polling=false;}
  },1000);
})();
