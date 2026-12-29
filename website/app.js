(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

  const looks = [
    {
      name: 'Material', code: 'Look 01 / 08',
      desc: 'Soft sage palettes and rounded bento surfaces built for calm all-day focus.',
      bg: './assets/bg-material.jpg', img: './assets/look-material.png',
      k1: 'Corners', v1: 'Soft & round', k2: 'Visualizer', v2: 'Wavy line'
    },
    {
      name: 'Arcade', code: 'Look 02 / 08',
      desc: 'Monospace typography, crisp offset shadows, and segmented pixel meters.',
      bg: './assets/bg-arcade.jpg', img: './assets/look-arcade.png',
      k1: 'Best for', v1: 'Playful desks', k2: 'Meters', v2: 'Segmented'
    },
    {
      name: 'Mica Quiet', code: 'Look 03 / 08',
      desc: 'Muted slate surfaces designed to blend seamlessly next to Windows 11 chrome.',
      bg: './assets/bg-mica.jpg', img: './assets/look-mica.png',
      k1: 'Best for', v1: 'Daily work', k2: 'Finish', v2: 'Muted slate'
    },
    {
      name: 'Neo', code: 'Look 04 / 08',
      desc: 'Bold dark outlines and punchy flat color blocks with electric accents.',
      bg: './assets/bg-neo.jpg', img: './assets/look-neo.png',
      k1: 'Best for', v1: 'Bold setups', k2: 'Type', v2: 'Monospace'
    },
    {
      name: 'Monochrome', code: 'Look 05 / 08',
      desc: 'Pure OLED black, stark white typography, and one sharp signal accent.',
      bg: './assets/bg-mono.jpg', img: './assets/look-mono.png',
      k1: 'Best for', v1: 'OLED panels', k2: 'Finish', v2: 'True black'
    },
    {
      name: 'Matte', code: 'Look 06 / 08',
      desc: 'Deep flat charcoal with calm blue and amber highlights and zero glare.',
      bg: './assets/bg-matte.jpg', img: './assets/look-matte.png',
      k1: 'Best for', v1: 'Dark setups', k2: 'Finish', v2: 'Flat matte'
    },
    {
      name: 'Liquid Glass', code: 'Look 07 / 08',
      desc: 'Translucent frosted capsules with subtle specular sheen over your desktop.',
      bg: './assets/bg-glass.jpg', img: './assets/look-glass.png',
      k1: 'Finish', v1: 'Frosted glass', k2: 'Depth', v2: 'Translucent'
    },
    {
      name: 'Minecraft', code: 'Look 08 / 08',
      desc: 'Overworld night grass-block cap, lime XP accents, and a Daylight Studio mode.',
      bg: './assets/bg-minecraft.jpg', img: './assets/look-minecraft.png',
      k1: 'Corners', v1: 'Pixel bevel', k2: 'Visualizer', v2: 'Lime XP bar'
    }
  ];

  const modules = [
    {
      tag: '01 \u00B7 Media Overlay', title: 'Kinetic lyrics',
      desc: 'Full-screen animated lyrics synced via LRCLIB with a live frequency visualizer tinted automatically to your playing track.',
      img: './assets/part-kinetic.jpg', alt: 'Avora full-screen Kinetic lyrics overlay with progress scrubber',
      meta: ['Local cache', 'Live track tint']
    },
    {
      tag: '02 \u00B7 Core Surface', title: 'Dynamic Island & orbs',
      desc: 'Two flat-material side orbs track the pill edge in lockstep on every frame. Click anywhere outside to retract cleanly without a cluttered close button.',
      img: './assets/part-island.png', alt: 'Expanded Avora Dynamic Island in Nord Minimal theme with no close button',
      meta: ['< 20 MB idle RAM', 'Click-outside retract']
    },
    {
      tag: '03 \u00B7 Window Physics', title: 'Fluid Funnel minimize & maximize',
      desc: 'Hardware V-Sync 144Hz+ S-curve minimize, restore, and EaseOutCubic maximize with cross-DPI border trimming and empty-shell capture guards.',
      img: './assets/part-genie.jpg', alt: 'Real desktop window curving through Fluid Funnel minimize',
      meta: ['144Hz+ V-Sync', 'Cross-DPI borderless']
    },
    {
      tag: '04 \u00B7 Environment', title: 'Air quality & sky',
      desc: 'Live 24-hour PM2.5 bar chart from Open-Meteo (Indian, US, or European scale) alongside sunrise, sunset, moon phase, and 6-slot forecasts.',
      img: './assets/part-aqi.png', alt: 'Avora Air Quality tab showing AQI index and 24-hour PM2.5 chart',
      meta: ['Open-Meteo API', 'US / IN / EU scales']
    },
    {
      tag: '05 \u00B7 Productivity', title: 'Tasks & 25m focus',
      desc: 'Add tasks straight from your clipboard and launch a distraction-free 25-minute Pomodoro timer directly inside the pill.',
      img: './assets/part-tasks.png', alt: 'Avora Tasks tab with clipboard import and 25-minute Pomodoro timer',
      meta: ['Clipboard import', 'Local-only storage']
    },
    {
      tag: '06 \u00B7 Hardware Controls', title: 'Volume & brightness mixer',
      desc: 'Direct master audio output and hardware DDC/CI monitor brightness sliders without ever opening Windows Settings.',
      img: './assets/part-mixer.png', alt: 'Avora Mixer tab with Master Output and Display Brightness sliders',
      meta: ['DDC/CI brightness', 'Quick mute']
    },
    {
      tag: '07 \u00B7 File Shelf', title: 'Zero-copy file tray',
      desc: 'Drag any file onto the island to keep it within reach. Paths are referenced only — Avora never duplicates or moves your files.',
      img: './assets/part-files.png', alt: 'Avora File Tray drop zone noting paths are referenced only',
      meta: ['Zero disk copies', 'Drag in & out']
    },
    {
      tag: '08 \u00B7 Visuals', title: '4K & theme wallpaper studio',
      desc: 'Apply 12 classic 3840\u00D72160 PNG wallpapers locally across 5 calm genres plus all 15 built-in theme wallpapers including Minecraft Overworld & Daylight.',
      img: './assets/part-wallpapers.jpg', alt: 'Avora 4K Wallpaper Studio gallery with 12 classic minimal wallpapers',
      meta: ['12 classic 4K PNG', '15 theme wallpapers']
    },
    {
      tag: '09 \u00B7 Special Theme', title: 'Minecraft Overworld & Daylight',
      desc: 'Voxel-beveled dark Overworld grass-block island and bright Daylight Studio look paired with a creeper-badge hotbar taskbar.',
      img: './assets/part-minecraft-light.jpg', alt: 'Avora Studio in full unclipped Minecraft Daylight light theme',
      meta: ['16th taskbar theme', 'Dark + Daylight']
    }
  ];

  // Mobile nav drawer
  const menuBtn = document.getElementById('menu-toggle');
  const navLinks = document.getElementById('nav-links');
  menuBtn?.addEventListener('click', (e) => {
    e.stopPropagation();
    const open = navLinks.classList.toggle('open');
    menuBtn.setAttribute('aria-expanded', String(open));
  });
  document.addEventListener('click', (e) => {
    if (navLinks && menuBtn && !navLinks.contains(e.target) && !menuBtn.contains(e.target)) {
      navLinks.classList.remove('open');
      menuBtn.setAttribute('aria-expanded', 'false');
    }
  });
  navLinks?.querySelectorAll('a').forEach((a) => a.addEventListener('click', () => {
    navLinks.classList.remove('open');
    menuBtn?.setAttribute('aria-expanded', 'false');
  }));

  // Scroll reveal
  const reveals = document.querySelectorAll('.reveal');
  if (reduced || !('IntersectionObserver' in window)) {
    reveals.forEach((el) => el.classList.add('in'));
  } else {
    const io = new IntersectionObserver((entries) => {
      for (const e of entries) {
        if (e.isIntersecting) {
          e.target.classList.add('in');
          io.unobserve(e.target);
        }
      }
    }, { threshold: 0.08, rootMargin: '0px 0px -24px 0px' });
    reveals.forEach((el) => {
      if (el.getBoundingClientRect().top < innerHeight * 0.96) el.classList.add('in');
      else io.observe(el);
    });
  }

  // Hero switcher (clean opacity crossfade, zero zoom!)
  const heroBg = document.getElementById('hero-bg');
  const heroShot = document.getElementById('hero-shot');
  const heroTabs = [...document.querySelectorAll('.hero-tab')];
  let heroIdx = 0;

  function setHeroLook(i) {
    heroIdx = (i + looks.length) % looks.length;
    const lk = looks[heroIdx];
    heroShot.style.opacity = '0.25';
    setTimeout(() => {
      heroShot.src = lk.img;
      heroShot.alt = `Avora ${lk.name} Studio Look`;
      heroBg.src = lk.bg;
      heroShot.style.opacity = '1';
    }, reduced ? 0 : 120);
    heroTabs.forEach((b, idx) => {
      const on = idx === heroIdx;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  heroTabs.forEach((btn) => btn.addEventListener('click', () => setHeroLook(Number(btn.dataset.look))));

  // Studio Looks Inspector Grid
  const lookBg = document.getElementById('look-bg');
  const lookImg = document.getElementById('look-img');
  const lookCode = document.getElementById('look-code');
  const lookTitle = document.getElementById('look-title');
  const lookDesc = document.getElementById('look-desc');
  const sk1 = document.getElementById('spec-k1');
  const sv1 = document.getElementById('spec-v1');
  const sk2 = document.getElementById('spec-k2');
  const sv2 = document.getElementById('spec-v2');
  const lookTiles = [...document.querySelectorAll('.look-tile')];
  let activeLook = 0;

  function setInspectorLook(i) {
    activeLook = (i + looks.length) % looks.length;
    const lk = looks[activeLook];
    lookBg.src = lk.bg;
    lookImg.src = lk.img;
    lookImg.alt = `${lk.name} studio look preview`;
    lookCode.textContent = lk.code;
    lookTitle.textContent = lk.name;
    lookDesc.textContent = lk.desc;
    sk1.textContent = lk.k1;
    sv1.textContent = lk.v1;
    sk2.textContent = lk.k2;
    sv2.textContent = lk.v2;
    lookTiles.forEach((t, idx) => t.classList.toggle('on', idx === activeLook));
  }
  lookTiles.forEach((t) => t.addEventListener('click', () => setInspectorLook(Number(t.dataset.selectLook))));
  document.getElementById('look-prev')?.addEventListener('click', () => setInspectorLook(activeLook - 1));
  document.getElementById('look-next')?.addEventListener('click', () => setInspectorLook(activeLook + 1));

  // Interactive Module Explorer
  const modTabs = [...document.querySelectorAll('.mod-tab')];
  const modImg = document.getElementById('mod-img');
  const modTag = document.getElementById('mod-tag');
  const modTitle = document.getElementById('mod-title');
  const modDesc = document.getElementById('mod-desc');
  const modMeta = document.getElementById('mod-meta');

  function setModule(i) {
    const m = modules[i];
    if (!m) return;
    modImg.src = m.img;
    modImg.alt = m.alt;
    modTag.textContent = m.tag;
    modTitle.textContent = m.title;
    modDesc.textContent = m.desc;
    modMeta.innerHTML = '';
    m.meta.forEach((lbl) => {
      const sp = document.createElement('span');
      sp.className = 'badge';
      sp.textContent = lbl;
      modMeta.appendChild(sp);
    });
    modTabs.forEach((b, idx) => {
      const on = idx === i;
      b.classList.toggle('on', on);
      b.setAttribute('aria-selected', String(on));
    });
  }
  modTabs.forEach((b) => b.addEventListener('click', () => setModule(Number(b.dataset.mod))));

  // Copy clone command buttons
  function bindCopy(btnId, statusId) {
    const btn = document.getElementById(btnId);
    const st = document.getElementById(statusId);
    btn?.addEventListener('click', async () => {
      const txt = btn.dataset.copy;
      try {
        await navigator.clipboard.writeText(txt);
        st.textContent = 'Copied: ' + txt;
      } catch {
        st.textContent = txt;
      }
      setTimeout(() => { st.textContent = ''; }, 3200);
    });
  }
  bindCopy('hero-copy-btn', 'hero-copy-status');
  bindCopy('dl-copy-btn', 'dl-copy-status');
})();
