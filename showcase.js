(() => {
  "use strict";
  const one = (selector, root = document) => root.querySelector(selector);
  const all = (selector, root = document) => Array.from(root.querySelectorAll(selector));
  const press = (selector, selected, root) => all(selector, root).forEach(button => {
    button.setAttribute("aria-pressed", String(selected(button)));
  });
  // Existing links to chapters of the original showcase retain their destinations.
  if (/^#ch-(0[1-9]|1[0-3])$/.test(location.hash)) {
    location.replace("archive.html" + location.hash);
    return;
  }

  const cameras = [
    {
      id: "F", name: ["Gallery", "展厅正面"],
      note: ["Focus stays between the red ring and the sign. Bloom softens the lettering, while the foreground still catches each drop.",
        "焦点落在红环和招牌之间。泛光柔化灯牌，近处的倒影里仍能看清雨点。"]
    },
    {
      id: "Wide", name: ["Street", "街景广角"],
      note: ["A higher camera takes in the street. Cool mist separates the rooftops, and a wider bloom spreads warm light along the canopy.",
        "抬高机位，以冷雾拉开楼宇的层次。加大泛光半径，让暖光沿着檐口和玻璃展柜散开。"]
    },
    {
      id: "A", name: ["Puddles", "水洼低机位"],
      note: ["The focus moves to the wet pavement. Ripples stay sharp as the sign, display and sculpture dissolve into circles of light.",
        "把焦点移到近处的水洼，保留沥青纹理和水面涟漪，让远处的灯牌、展柜和红环一起化成散景。"]
    }
  ];
  const panels = [
    { image: "after-launchpad", label: "0.10.0  /  LAUNCHPAD", alt: ["Launchpad expanded with optical flow and normal settings next to Rainline", "展开 Launchpad 的光流、法线模式与纹理法线参数，右侧为雨夜成片"] },
    { image: "after-solaris", label: "0.10.0  /  SOLARIS", alt: ["SOLARIS exposure, bloom intensity, radius and haze controls", "展开 SOLARIS 的曝光、泛光强度、半径和雾化参数"] },
    { image: "after-rainline", label: "0.10.0  /  RAINLINE_AIR", alt: ["Rainline_Air camera controls for clip distances, height, field of view and pitch", "展开 Rainline_Air 的裁剪距离、机位高度、视场角和俯角参数"] }
  ];
  const workspace = [
    ...panels,
    { image: "relight", label: "0.10.0  /  RELIGHT", alt: ["Four lights and the ReLight controls in Add-ons", "Add-ons 中的四盏灯和 ReLight 独立灯光控件"] },
    { image: "before", label: "0.8.3  /  FX", alt: ["Offline ReShade 0.8.3 with its previous toolbar and FX list", "Offline ReShade 0.8.3 的旧版工具栏与效果列表"] }
  ];
  // Display names and the uniform to call out in the collapsed row.
  const annotations = {
    MartysMods_Launchpad: ["Launchpad", "NORMALS_MODE", ["Normals", "法线模式"],
      ["Prepares depth-based normals for effects later in the stack.", "为后续效果准备基于深度的法线。"]],
    MartysMods_Clarity: ["Clarity", "EFFECT_RADIUS", ["Radius", "半径"],
      ["Balance foreground texture against distant contrast before adding mist.", "分开控制近处纹理与远处对比度，再叠加薄雾。"]],
    RainlineMist: ["RainlineMist", "Mist", ["Mist", "雾量"],
      ["Build the light field and depth haze. Glass protection is local to this framing.", "计算灯光散射和深度雾。玻璃保护区域随当前机位设定。"]],
    RainlinePavement: ["RainlinePavement", "Ripples", ["Ripples", "涟漪"],
      ["Project ripples and splashes onto the road using camera height, tilt and field of view.", "结合机位高度、俯角和视场角，把涟漪与雨滴飞溅投到路面。"]],
    MartysMods_DOF: ["Depth of Field", "FSTOPS", ["ƒ/", "ƒ/"],
      ["Blur away from the focal plane. RAW_FOCUS_PLANE_DEPTH is the raw slider value, not a distance in metres.", "由焦平面决定虚化范围。RAW_FOCUS_PLANE_DEPTH 为原始滑块值，单位并非米。"]],
    RainlineRain: ["RainlineRain", "Density", ["Density", "雨量"],
      ["Composite streaks after lens blur. A fixed seed keeps each drop in place on replay.", "景深后合成雨丝，固定随机种子让雨滴的位置在复验时保持一致。"]],
    MartysMods_SOLARIS: ["SOLARIS", "HDR_BLOOM_INT", ["Bloom", "泛光"],
      ["Spread highlights around the sign and its reflection, then balance exposure.", "柔化招牌及倒影周围的高光，并调整整体曝光。"]],
    MartysMods_ReGrade: ["ReGrade", "GRADE_SATURATION", ["Saturation", "饱和度"],
      ["Cool the shadows and keep the amber highlights distinct with separate color and tone controls.", "分开调节暗部和高光的色彩与明暗，保留冷蓝的街道与琥珀色灯光。"]],
    MartyMods_FilmGrain: ["Film Grain", "GRAIN_INTENSITY_ANALOG", ["Grain", "颗粒"],
      ["Add a fine layer of grain after the color grade.", "调色完成后，在成片上加入细微颗粒。"]]
  };
  const selected = {
    MartysMods_Launchpad: "NORMALS_MODE TEXTURED_NORMALS_RADIUS TEXTURED_NORMALS_INTENSITY OPTICAL_FLOW_Q",
    MartysMods_Clarity: "EFFECT_RADIUS DEPTH_MOD FG_BG_BALANCE TEXTURE_INTENSITY_FG TEXTURE_INTENSITY_BG HDR_INTENSITY_FG HDR_INTENSITY_BG",
    RainlineMist: "Mist LowMist AirLight Scatter NearClip FarClip GlassProtection GlassCenter GlassRadius GlassDistance",
    RainlinePavement: "Ripples Splashes RoadY EyeHeight Pitch VFov",
    MartysMods_DOF: "FSTOPS FOCAL_LENGTH RAW_FOCUS_PLANE_DEPTH BLUR_INT_PCT BOKEH_INTENSITY BOKEH_GAMMA BOKEH_ANAMORPH_RATIO RING_COUNT_MAX",
    RainlineRain: "Density Wind Exposure Seed",
    MartysMods_SOLARIS: "HDR_BLOOM_INT HDR_BLOOM_RADIUS HDR_BLOOM_HAZYNESS HDR_EXPOSURE HDR_WHITEPOINT BLOOM_HQ_DOWNSAMPLING",
    MartysMods_ReGrade: "GRADE_SATURATION GRADE_CONTRAST GRADE_VIBRANCE INPUT_LIFT_COLOR INPUT_GAMMA_COLOR INPUT_GAIN_COLOR TONECURVE_HIGHLIGHTS TONECURVE_SHADOWS VIGNETTE_RATIO",
    MartyMods_FilmGrain: "GRAIN_INTENSITY_ANALOG GRAIN_SIZE GRAIN_DISPERSION_ANALOG GRAIN_SAT GRAIN_FPS"
  };
  const rainlineStack = rainlineSettings.Pipeline.Techniques.split(",").map(entry => {
    const [id,file] = entry.split("@");
    return {id,file,keys:selected[id].split(" ")};
  });

  let camera = 0, screen = 0, panel = 0, lang = "en";
  const t = pair => pair[lang === "zh" ? 1 : 0];
  const raw = value => Array.isArray(value) ? value[camera] : value;
  function setting(file, key) {
    return raw(rainlineSettings[file][key]).split(",").map(number => Number(Number(number).toFixed(5))).join(", ");
  }
  // Chrome treats a linked local INI as a text page. Use an exact in-memory
  // copy for offline downloads, keeping the static file URL on GitHub Pages.
  if (location.protocol === "file:") {
    one("#ini").addEventListener("click", event => {
      event.preventDefault();
      const blocks = Object.entries(rainlineSettings).map(([section, fields]) => {
        const header = section === "Pipeline" ? "" : "[" + section + "]\r\n";
        return header + Object.entries(fields).map(([k,v]) => k + "=" + raw(v)).join("\r\n");
      });
      const data = new Blob([blocks.join("\r\n\r\n") + "\r\n\r\n"], {type:"application/octet-stream"});
      const link = document.createElement("a");
      link.href = URL.createObjectURL(data);
      link.download = one("#ini span").textContent;
      link.click();
      setTimeout(() => URL.revokeObjectURL(link.href), 30000);
    });
  }
  const dialog = one("#lightbox");
  const dialogBody = one(".lightbox-body");
  const menu = one(".menu");
  const setMenu = open => {
    menu.setAttribute("aria-expanded", String(open));
    one(".bar").classList.toggle("expanded", open);
  };
  menu.addEventListener("click", () => setMenu(menu.getAttribute("aria-expanded") !== "true"));
  document.addEventListener("click", event => {
    if (!menu.contains(event.target)) setMenu(false);
  });
  document.addEventListener("keydown", event => {
    if (event.key === "Escape" && menu.getAttribute("aria-expanded") === "true") {
      setMenu(false);
      menu.focus();
    }
  });
  const bar = one(".bar");
  const sections = all("main > section[id]");
  const sectionLinks = all("#primary a[href^='#']");
  function updateBar() {
    bar.classList.toggle("solid", scrollY > 32);
    const current = sections.filter(section => section.getBoundingClientRect().top <= bar.offsetHeight + 64).pop();
    sectionLinks.forEach(link => {
      if (current && link.hash === "#" + current.id) link.setAttribute("aria-current", "location");
      else link.removeAttribute("aria-current");
    });
  }
  window.addEventListener("scroll", updateBar, { passive:true });
  window.addEventListener("resize", () => { setMenu(false); updateBar(); });

  function el(tag, text, className) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text) node.textContent = text;
    return node;
  }
  function renderStack() {
    const stack = one("#stack");
    const opened = all("details[open]", stack).map(row => row.dataset.id);
    stack.replaceChildren(...rainlineStack.map(({id,file,keys}) => {
      const [name, key, label, description] = annotations[id];
      const item = el("details");
      item.dataset.id = id;
      item.open = opened.includes(id);
      const summary = el("summary");
      const value = t(label) + (key === "FSTOPS" ? "" : " ") + setting(file, key);
      const plus = el("span", "", "plus");
      plus.setAttribute("aria-hidden", "true");
      summary.append(el("span",name), el("span",value,"value"), plus);
      const params = el("div", "", "params");
      const list = el("dl");
      keys.forEach(name => {
        const pair = el("div");
        pair.append(el("dt",name), el("dd",setting(file,name)));
        list.append(pair);
      });
      params.append(el("code",file), el("p",t(description)), list);
      item.append(summary, params);
      return item;
    }));
  }

  function showCamera(index) {
    camera = (index + cameras.length) % cameras.length;
    const { id, name, note } = cameras[camera];
    const base = "rainline/Rainline-" + id;
    const title = t(name);
    const after = one("#comparison .after");
    const before = one("#comparison .before");
    const cover = one(".cover");
    cover.src = after.src = base + ".jpg";
    before.src = base + "-before.jpg";
    cover.alt = after.alt = title + t([" with Rainline FX", "，Rainline 后期成片"]);
    before.alt = title + t([" before post-processing", "，后期处理前"]);
    one(".frame strong").textContent = one("#shot-name").textContent = title;
    one(".frame small").textContent = "RAINLINE / " + id.toUpperCase() + "  ·  4K";
    one("#shot-note").textContent = t(note);
    one("#ini").href = base + ".ini";
    one("#ini span").textContent = "Rainline-" + id + ".ini";
    press("[data-camera]", button => Number(button.dataset.camera) === camera);
    if (dialog.dataset.view === "comparison") one("#lightbox-title").textContent = "Rainline  /  " + title;
    renderStack();
  }
  function showUI(index) {
    screen = (index + workspace.length) % workspace.length;
    const isFX = screen < panels.length;
    if (isFX) panel = screen;
    const data = workspace[screen];
    const link = one("#ui-shot");
    const src = "assets/ui-" + data.image + "-1600.jpg";
    link.href = one("img",link).src = src;
    one("img",link).alt = t(data.alt);
    const label = "OFFLINE RESHADE " + data.label;
    one("#ui-name").textContent = label;
    one(".ui-panels").hidden = !isFX;
    one("#ui-name").hidden = isFX;
    press("[data-panel]", button => Number(button.dataset.panel) === panel);
    press("[data-ui]", button => Number(button.dataset.ui) === (isFX ? 0 : screen - panels.length + 1));
    const current = one("[data-ui][aria-pressed=true] .ui-description");
    one(".mobile-description").replaceChildren(...Array.from(current.children).map(node => node.cloneNode(true)));
    if (dialog.dataset.view === "ui") {
      one("#lightbox-title").textContent = label;
      const img = el("img");
      img.src = src;
      img.alt = t(data.alt);
      dialogBody.replaceChildren(img);
    }
  }
  all("[data-camera]").forEach(button => button.addEventListener("click", () => showCamera(+button.dataset.camera)));
  all("[data-panel]").forEach(button => button.addEventListener("click", () => showUI(+button.dataset.panel)));
  all("[data-ui]").forEach(button => button.addEventListener("click", () => {
    const group = Number(button.dataset.ui);
    showUI(group === 0 ? panel : panels.length + group - 1);
  }));
  function step(amount) {
    if (dialog.dataset.view === "ui") showUI(screen + amount);
    else if (dialog.dataset.view !== "glass") showCamera(camera + amount);
  }
  all("[data-step]").forEach(button => button.addEventListener("click", () => step(+button.dataset.step)));

  // Each branch replays a real render from the same camera and focus setting.
  const diagram = one(".loop");
  all("[data-route]", diagram).forEach(button => button.addEventListener("click", () => {
    const path = button.dataset.route;
    press("[data-route]", node => node === button, diagram);
    all("[data-render]", diagram).forEach(node => node.hidden = node.dataset.render !== path);
    all("[data-result]", diagram).forEach(node => node.hidden = node.dataset.result !== path);
  }));

  // Keep the last split when moving between either full-frame mode and Compare.
  function setupViewer(viewer) {
    const photo = one(".photo", viewer);
    const range = one("input", photo);
    const markers = all(".markers > span", photo);
    let lastSplit = Number(range.value);
    function setSplit(value) {
      range.value = String(value);
      const split = Number(range.value);
      const mode = split === 0 ? "after" : split === 100 ? "before" : "split";
      if (mode === "split") lastSplit = split;
      photo.style.setProperty("--split", split + "%");
      range.setAttribute("aria-valuetext", split + "%");
      one(".divider", photo).hidden = mode !== "split";
      markers[0].hidden = split < 18;
      markers[1].hidden = split > 82;
      press("[data-mode]", button => button.dataset.mode === mode, viewer);
    }
    range.addEventListener("input", () => setSplit(range.value));
    range.addEventListener("keydown", event => {
      if (!["ArrowLeft","ArrowRight","ArrowDown","ArrowUp"].includes(event.key)) return;
      event.preventDefault();
      const direction = ["ArrowLeft","ArrowDown"].includes(event.key) ? -1 : 1;
      setSplit(Number(range.value) + direction * (event.shiftKey ? 10 : 1));
    });
    all("[data-mode]", viewer).forEach(button => button.addEventListener("click", () => {
      setSplit({before:100, after:0, split:lastSplit}[button.dataset.mode]);
    }));
    one(".expand", viewer).addEventListener("click", () => openLightbox(viewer.id));
    setSplit(lastSplit);
  }
  all(".viewer").forEach(setupViewer);

  let returnSlot, opener;
  function openLightbox(view) {
    opener = document.activeElement;
    dialog.dataset.view = view;
    if (view === "ui") showUI(screen);
    else {
      const viewer = document.getElementById(view);
      returnSlot = document.createComment("expanded comparison");
      viewer.before(returnSlot);
      dialogBody.replaceChildren(viewer);
      one("#lightbox-title").textContent = view === "glass" ? t(["Glass focus","玻璃瓶的焦点"]) : "Rainline  /  " + t(cameras[camera].name);
    }
    dialog.showModal();
  }
  one("#ui-shot").addEventListener("click", event => {
    if (event.metaKey || event.ctrlKey || event.shiftKey) return;
    event.preventDefault();
    openLightbox("ui");
  });
  dialog.addEventListener("keydown", event => {
    if (event.target.matches("input")) return;
    if (event.key === "ArrowLeft") step(-1);
    if (event.key === "ArrowRight") step(1);
  });
  dialog.addEventListener("click", event => {
    if (event.target === dialog || event.target.closest(".close") ||
        (dialog.dataset.view === "ui" && event.target.matches("img"))) dialog.close();
  });
  dialog.addEventListener("close", () => {
    if (returnSlot) returnSlot.replaceWith(dialogBody.firstElementChild);
    else dialogBody.replaceChildren();
    returnSlot = null;
    delete dialog.dataset.view;
    opener?.focus({preventScroll:true});
  });

  function setLanguage(value, manual = false) {
    lang = /^zh/i.test(value) ? "zh" : "en";
    const zh = lang === "zh";
    document.documentElement.lang = zh ? "zh-CN" : "en";
    press("[data-lang]", button => button.dataset.lang === lang);
    all("[data-label]").forEach(node => node.setAttribute("aria-label", t(node.dataset.label.split("|"))));
    all("[data-alt]").forEach(node => node.alt = t(node.dataset.alt.split("|")));
    all("[data-guide]").forEach(link => {
      link.href = link.href.replace(/README(?:\.zh-CN)?\.md$/, zh ? "README.zh-CN.md" : "README.md");
    });
    one("#archive").href = "archive.html#" + lang;
    showCamera(camera);
    showUI(screen);
    if (manual) {
      try { localStorage.setItem("ors-showcase-lang",lang); } catch {}
      const url = new URL(location.href);
      if (/^#(en|zh)$/.test(url.hash)) url.hash = "";
      url.searchParams.set("lang",lang);
      try { history.replaceState(null,"",url); } catch {}
    }
    updateBar();
  }
  all("[data-lang]").forEach(button => button.addEventListener("click", () => setLanguage(button.dataset.lang,true)));
  const url = new URL(location.href);
  let saved;
  try { saved = localStorage.getItem("ors-showcase-lang"); } catch {}
  const fromHash = /^#(en|zh)$/.test(url.hash) ? url.hash.slice(1) : "";
  setLanguage(url.searchParams.get("lang") || fromHash || saved || navigator.language);
})();
