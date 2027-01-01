'use strict';
(() => {
  const $ = id => document.getElementById(id);
  const glyph = {
    plus: 'M12 5v14M5 12h14',
    text: 'M4 7V4h16v3M12 4v16M8 20h8',
    help: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M9.2 9a3 3 0 1 1 4.6 2.55Q12 12.4 12 14m0 3h.01',
    power: 'M12 2v10M5.7 5.7a9 9 0 1 0 12.6 0',
    rotate: 'M20 5v5h-5M4 19v-5h5M4 10a8.3 8.3 0 0 1 15.6-2l.4 2M4 14l.4 2A8.3 8.3 0 0 0 20 14',
    copy: 'M9 8h10q2 0 2 2v10q0 2-2 2H9q-2 0-2-2V10q0-2 2-2M16 5V4q0-2-2-2H5Q3 2 3 4v11q0 2 2 2',
    wifi: 'M2 8a16 16 0 0 1 20 0M5 12a11 11 0 0 1 14 0M8 16a6.2 6.2 0 0 1 8 0M12 20h.01',
    network: 'M12 8v8M5 16v-4h14v4M9 3h6v5H9zM2 16h6v5H2zM16 16h6v5h-6z',
    disk: 'M2 13l3-9h14l3 9v6q0 2-2 2H4q-2 0-2-2zM2 13h20M6 17h.1m3 0h.1',
    folder: 'M3 5q0-1 2-1h5l3 3h7q1 0 1 2v9q0 2-2 2H5q-2 0-2-2zM3 10h18',
    search: 'M17.5 10.5a7 7 0 1 1-14 0 7 7 0 0 1 14 0M16 16l5 5',
    pc: 'M4 4h16q2 0 2 2v9q0 2-2 2H4q-2 0-2-2V6q0-2 2-2M12 17v4m-5 0h10',
    phone: 'M8 2h8q2 0 2 2v16q0 2-2 2H8q-2 0-2-2V4q0-2 2-2M11 18h2',
    pad: 'M5 2h14q2 0 2 2v16q0 2-2 2H5q-2 0-2-2V4q0-2 2-2M11 18h2',
    game: 'M8 6h8q4 0 5 6l1 5q0 5-5 0l-2-2H9l-2 2q-5 5-5 0l1-5q1-6 5-6M6 11h4M8 9v4m7-1h.2m2.5-2h.2',
    edit: 'M4 15 16 3a2 2 0 0 1 3 0l2 2a2 2 0 0 1 0 3L9 20l-6 1 1-6M14 5l5 5',
    x: 'm6 6 12 12M18 6 6 18',
    upload: 'M4 15v4q0 2 2 2h12q2 0 2-2v-4M12 16V3m-5 5 5-5 5 5',
    download: 'M4 16v3q0 2 2 2h12q2 0 2-2v-3M12 3v12m-5-5 5 5 5-5',
    stop: 'M5 5l14 14M19 5 5 19',
    trash: 'M3 6h18M9 6V3h6v3M5 6l1 14q0 1 2 1h8q2 0 2-1l1-14M10 10v7m4-7v7',
    link: 'M10 13a5 5 0 0 0 7 .5l4-4a5 5 0 0 0-7-7L12 5M14 11a5 5 0 0 0-7-.5l-4 4a5 5 0 0 0 7 7l2-2.5',
    picture: 'M4 3h16q1 0 1 2v14q0 2-2 2H5q-2 0-2-2V5q0-2 1-2M3 17l6-6 4 4 3-3 5 5M16 8h.1',
    media: 'M4 3h16q1 0 1 2v14q0 2-2 2H5q-2 0-2-2V5q0-2 1-2M10 8v8l6-4z',
    archive: 'M3 4h18v5H3zM5 9v12h14V9M10 13h4',
    document: 'M5 2h9l5 5v15H5zM14 2v6h5M9 12h6m-6 4h5',
    other: 'M5 2h9l5 5v15H5zM14 2v6h5',
    pause: 'M8 5v14m8-14v14',
    play: 'M6 3v18l15-9z'
  };
  const icon = n => '<svg aria-hidden="true" viewBox="0 0 24 24" class="ico"><path d="' +
      (glyph[n] || glyph.other) + '"/></svg>';
  const btn = (el, n, t = '') => {
    el.innerHTML = icon(n);
    if (t) el.append(document.createTextNode(t))
  };
  document.querySelectorAll('[data-icon]').forEach(el => btn(el, el.dataset.icon, el.textContent));
  const node = (tag, cls, text) => {
    let e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text != null) e.textContent = text;
    return e
  };
  const side = node('div', 'sidecol');
  $('app').append(side);
  side.append($('connect'), document.querySelector('.peers'));
  const settings = new URLSearchParams(location.hash.slice(1));
  history.replaceState(null, '', location.pathname);
  const device = /iPad|Tablet/.test(navigator.userAgent) ||
          navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1 ?
      ['pad', '我的平板'] :
      /iPhone|Android|Mobile/.test(navigator.userAgent) ?
      ['phone', '我的手机'] :
      /SteamOS|Steam Deck/.test(navigator.userAgent) ?
      ['game', '我的掌机'] :
      ['pc', /Windows/.test(navigator.userAgent) ? 'Windows 设备' : '我的电脑'];
  $('alias').value = device[1];
  let s = null, phase = 'starting', polling = false, filter = 'all', listHash = '', inviteHash = '',
      membersHash = '', qrUrl = '', popup = null, lastFocus = null, notice, cycle = 0;
  function toast(t) {
    $('toast').textContent = t;
    $('toast').hidden = false;
    clearTimeout(notice);
    notice = setTimeout(() => $('toast').hidden = true, 3200)
  }
  function net(ok) {
    $('net').classList.toggle('out', !ok);
    $('net').lastElementChild.textContent = ok ? '已连接' : '正在重连'
  }
  function hideDialog() {
    if ($('overlay').hidden) return;
    $('overlay').hidden = true;
    $('mbody').replaceChildren();
    popup = null;
    if (lastFocus && lastFocus.isConnected) lastFocus.focus({preventScroll: true});
  }
  function modal(title, content, label, fn, red = false) {
    if ($('overlay').hidden) lastFocus = document.activeElement;
    $('mtitle').textContent = title;
    $('mbody').replaceChildren();
    if (typeof content === 'string')
      $('mbody').textContent = content;
    else
      $('mbody').append(content);
    $('ok').classList.toggle('danger', red);
    $('ok').textContent = label || '知道了';
    $('ok').disabled = false;
    $('back').hidden = !fn;
    $('overlay').hidden = false;
    popup = async () => {
      let curr = popup;
      $('ok').disabled = true;
      try {
        if (fn && await fn() === false) return;
        if (curr === popup) hideDialog()
      } catch (e) {
        toast(e.message)
      } finally {
        $('ok').disabled = false
      }
    };
    ($('mbody').querySelector('input,textarea') || $('ok')).focus({preventScroll: true})
  }
  $('back').onclick = $('mx').onclick = hideDialog;
  $('overlay').onclick = e => {
    if (e.target === $('overlay')) hideDialog()
  };
  $('ok').onclick = () => popup && popup();
  document.addEventListener('keydown', e => {
    if (!popup) return;
    if (e.key === 'Escape')
      hideDialog();
    else if (e.key === 'Enter' && (e.target.nodeName === 'INPUT' || e.ctrlKey) && !$('ok').disabled) {
      e.preventDefault();
      popup()
    } else if (e.key === 'Tab') {
      let nodes = [...$('overlay').querySelectorAll('button:not([hidden]),input,textarea,a')],
          idx = nodes.indexOf(document.activeElement);
      if (idx === (e.shiftKey ? 0 : nodes.length - 1)) {
        e.preventDefault();
        nodes[e.shiftKey ? nodes.length - 1 : 0].focus()
      }
    }
  });
  function message(t, description, action, fn) {
    phase = 'end';
    cycle++;
    hideDialog();
    for (const id of ['app', 'exit', 'net', 'join']) $(id).hidden = true;
    const area = $('status');
    area.hidden = false;
    area.replaceChildren(node('h2', '', t), node('p', '', description));
    area.firstChild.style.justifyContent = 'center';
    if (action) {
      const b = node('button', 'primary', action);
      b.onclick = fn;
      area.append(b)
    }
  }
  function joinPage(msg = '') {
    cycle++;
    phase = 'join';
    s = null;
    listHash = inviteHash = membersHash = '';
    hideDialog();
    resetJobs();
    $('rows').replaceChildren();
    $('qr').replaceChildren();
    $('pin').textContent = '';
    $('devices').replaceChildren();
    for (const id of ['app', 'exit', 'status', 'net']) $(id).hidden = true;
    $('join').hidden = false;
    $('joinmsg').textContent = msg;
    $('code').value = '';
  }
  function err(msg, status = 0) {
    let e = new Error(msg);
    e.status = status;
    return e
  }
  async function api(route, data) {
    let options = {headers: {'X-Jinchuan': '1'}, cache: 'no-store'};
    if (data !== undefined) {
      options.method = 'POST';
      options.body = JSON.stringify(data);
      options.headers['Content-Type'] = 'application/json'
    }
    let res;
    const ctrl = new AbortController();
    options.signal = ctrl.signal;
    const t = setTimeout(() => ctrl.abort(), 12000);
    try {
      res = await fetch('/api/' + route, options);
      let obj = await res.json();
      if (!res.ok) throw err(obj.error || '操作失败', res.status);
      return obj
    } catch (e) {
      if (e.status) throw e;
      throw err('连接已中断，请检查网络和主机。')
    } finally {
      clearTimeout(t)
    }
  }
  function qr(url) {
    let q = window.JCQr(url), count = q.getModuleCount(), d = '';
    for (let y = 0; y < count; y++)
      for (let x = 0; x < count; x++)
        if (q.isDark(y, x)) d += 'M' + (x + 4) + ' ' + (y + 4) + 'h1v1h-1Z';
    return '<svg xmlns="http://www.w3.org/2000/svg" aria-label="扫码加入互传" viewBox="0 0 ' +
        (count + 8) + ' ' + (count + 8) + '"><rect width="100%" height="100%" fill="white"/><path d="' +
        d + '" fill="#111216"/></svg>';
  }
  let showIP = false, copyURL = '';
  function renderAddress() {
    const invite = s.invite;
    if (!invite || !invite.urls.length) return;
    const link = invite.urls[$('nic').selectedIndex] || invite.urls[0];
    const short = link.alias && !showIP;
    qrUrl = link.url + '/#join=' + invite.secret;
    copyURL = short ? 'http://' + link.alias : link.url;
    $('address').textContent = short ? link.alias : link.url.slice(7);
    $('address').title = '复制 ' + copyURL;
    $('address').classList.toggle('short-url', !!short);
    $('switch-address').hidden = !link.alias;
    $('switch-address').textContent = short ? '用 IP' : '短网址';
    $('switch-address').title = short ? '短网址打不开时，切换至数字地址' : '切换回短网址';
    $('qr').innerHTML = qr(qrUrl);
  }
  $('nic').onchange = () => {
    showIP = false;
    renderAddress()
  };
  $('switch-address').onclick = () => {
    showIP = !showIP;
    renderAddress()
  };
  $('qr').onclick = () => {
    const section = node('div');
    const big = node('div', 'bigqr');
    big.innerHTML = qr(qrUrl);
    section.append(big, node('div', 'bigpin', $('pin').textContent), node('div', 'bigaddr', copyURL));
    modal('扫码加入互传', section, '完成')
  };
  async function copyText(text) {
    if (navigator.clipboard && window.isSecureContext) {
      try {
        await navigator.clipboard.writeText(text);
        return true
      } catch {
      }
    }
    let temp = node('textarea');
    temp.value = text;
    temp.style.cssText = 'position:fixed;top:0;left:0;opacity:0';
    document.body.append(temp);
    temp.focus();
    temp.select();
    temp.setSelectionRange(0, text.length);
    let yes = false;
    try {
      yes = document.execCommand('copy')
    } catch {
    }
    temp.remove();
    return yes
  }
  async function copyOrShow(text) {
    if (await copyText(text)) {
      toast('已复制');
      return true
    }
    let box = node('textarea');
    box.readOnly = true;
    box.value = text;
    modal('长按选择并复制', box, '完成');
    box.select();
    return false
  }
  $('copy').onclick = $('address').onclick = () => copyOrShow(copyURL);
  const pretty = b => {
    let u = 0;
    while (b >= 1024 && u < 4) {
      b /= 1024;
      u++
    }
    return (u === 0 ? b : b.toFixed(b >= 100 ? 0 : 1)) + ' ' + ['B', 'KB', 'MB', 'GB', 'TB'][u]
  };
  function shortTime(t) {
    let d = new Date(t), n = new Date(), fix = s => String(s).padStart(2, '0');
    return (d.toDateString() === n.toDateString() ? '' : (d.getMonth() + 1) + '/' + d.getDate() + ' ') +
        fix(d.getHours()) + ':' + fix(d.getMinutes())
  }
  function tile(name) {
    let ext = name.split('.').pop().toLowerCase();
    let kind = /^(png|jpe?g|gif|bmp|webp|heic|tif|svg|avif)$/.test(ext) ? 'picture' :
        /^(mp3|ogg|wav|flac|m4a|mp4|mov|webm|mkv|avi)$/.test(ext)       ? 'media' :
        /^(zip|rar|tar|gz|7z|iso|xz)$/.test(ext)                        ? 'archive' :
        /^(txt|md|docx?|pptx?|xls[xm]?|csv)$/.test(ext)                 ? 'document' :
        ext === 'pdf'                                                   ? 'pdf' :
                                                                          'other';
    let box = node('div', 'ft ' + kind);
    box.innerHTML = icon(kind === 'pdf' ? 'document' : kind);
    return box
  }
  function action(ic, title, fn, cls = '') {
    const el = node('button', 'icon ' + cls);
    el.title = title;
    el.setAttribute('aria-label', title);
    btn(el, ic);
    el.onclick = fn;
    return el
  }
  function rename() {
    const inp = node('input');
    inp.value = s.me.name;
    inp.maxLength = 24;
    inp.setAttribute('aria-label', '新设备名称');
    modal('修改设备名称', inp, '保存', async () => {
      if (!inp.value.trim()) {
        toast('请输入设备名称');
        return false
      }
      await api('name', {name: inp.value.trim()});
      await poll()
    });
    inp.select()
  }
  function render(state) {
    s = state;
    phase = 'in';
    net(true);
    $('net').hidden = $('exit').hidden = $('app').hidden = false;
    $('join').hidden = $('status').hidden = true;
    const h = s.me.host;
    $('app').classList.toggle('guest', !h);
    $('folder').hidden = $('connect').hidden = !h;
    btn($('exit'), 'power', h ? '结束互传' : '退出互传');
    const invHash = JSON.stringify(s.invite);
    if (invHash !== inviteHash) {
      if (h) {
        let a = s.invite;
        $('pin').textContent = a.code.slice(0, 3) + ' ' + a.code.slice(3);
        $('nolink').hidden = a.urls.length !== 0;
        $('address-block').hidden = !a.urls.length;
        let idx = $('nic').selectedIndex;
        $('nic').replaceChildren(...a.urls.map(
            (link, i) => new Option(link.name + ' · ' + link.url.split('/')[2].split(':')[0], i)));
        $('nic-box').hidden = a.urls.length < 2;
        if (idx >= 0 && idx < a.urls.length) $('nic').selectedIndex = idx;
        renderAddress();
      }
      inviteHash = invHash;
    }
    const key = JSON.stringify(s.members);
    if (key !== membersHash) {
      $('people').textContent = s.members.length;
      $('devices').replaceChildren();
      for (const m of s.members) {
        const own = m.id === s.me.id;
        let row = node('div', 'peer'), logo = node('div', 'pic'), meta = node('div', 'fileinfo');
        logo.innerHTML = icon(/掌机|ROG Ally|Steam Deck/i.test(m.name) ? 'game' : m.kind);
        logo.append(node('i', 'online'));
        let title = node('div', 'name', m.name);
        title.title = m.name;
        meta.append(
            title,
            node('div', 'sub', m.host ? (own ? '本机 · 主机' : '主机') : (own ? '本机' : '已连接')));
        row.append(logo, meta);
        if (own) row.append(action('edit', '修改设备名称', rename));
        $('devices').append(row);
      }
      $('note').textContent =
          h ? '互传结束后，文件将保留在主机的收件箱。' : '共享文件保存在主机上，已连接的设备均可下载。';
      membersHash = key;
    }
    $('space').hidden = !h || s.free < 0;
    $('free').textContent = pretty(s.free) + ' 可用';
    $('used').parentNode.hidden = s.capacity <= 0;
    if (s.capacity > 0) {
      $('used').style.width = Math.min(100, Math.max(0, 100 - s.free * 100 / s.capacity)) + '%';
      $('used').parentNode.title = '已用 ' + pretty(s.capacity - s.free) + '，共 ' + pretty(s.capacity)
    }
    const k = JSON.stringify(s.files);
    if (k !== listHash) {
      listHash = k;
      renderFiles()
    }
  }
  async function poll() {
    if (polling || phase === 'end' || phase === 'join') return;
    polling = true;
    let cur = cycle;
    try {
      let value = await api('state');
      if (cur === cycle) render(value)
    } catch (e) {
      if (cur !== cycle) return;
      if (e.status === 401)
        joinPage(s ? '连接已失效，请向主机确认新连接码。' : '');
      else if (phase === 'starting')
        message('暂时无法连接', '请检查主机是否正在运行。', '重新连接', () => location.reload());
      else
        net(false)
    } finally {
      polling = false
    }
  }
  function renderFiles() {
    if (!s) return;
    const word = $('keyword').value.trim().toLowerCase(), all = s.files;
    if (!all.length) filter = 'all';
    let chosen = all.filter(
        f => (!word || (f.name + ' ' + f.sender).toLowerCase().includes(word)) &&
            (filter === 'all' || f.mine === (filter === 'mine')));
    $('count').textContent = all.length;
    $('filters').hidden = !all.length;
    document.querySelectorAll('[data-filter]')
        .forEach(b => b.classList.toggle('active', b.dataset.filter === filter));
    $('empty').hidden = !!chosen.length;
    $('empty').querySelector('strong').textContent = !all.length ? '还没有共享文件' : '没有匹配的文件';
    $('empty').querySelector('p').textContent =
        !all.length ? '发送后，已连接的设备都能在这里下载' : '换个关键词，或切换到“全部”查看';
    $('rows').replaceChildren();
    const fragment = document.createDocumentFragment();
    for (const file of chosen) {
      const row = node('div', 'row'), info = node('div', 'fileinfo'),
            title = node('div', 'name', file.name), meta = node('div', 'sub'),
            ops = node('div', 'flex rowactions');
      const name = file.mine ? '我' : file.sender;
      title.title = file.name;
      meta.append(
          pretty(file.size), node('span', 'dot', '·'), name, node('span', 'dot', '·'),
          shortTime(file.time));
      meta.title = name;
      const path = '/file/' + file.id;
      if (/\.txt$/i.test(file.name) && file.size <= 131072) {
        let button = node('button', 'subtle', '查看');
        button.onclick = async () => {
          try {
            let res = await fetch(path);
            if (!res.ok) throw new Error();
            let txt = await res.text(), area = node('textarea');
            area.readOnly = true;
            area.value = txt;
            area.setAttribute('aria-label', '文字内容');
            modal(file.name, area, '复制文字', () => copyOrShow(txt))
          } catch {
            toast('无法读取文字，请刷新列表。')
          }
        };
        ops.append(button)
      }
      let a = node('a', 'btn download');
      a.href = path;
      a.download = file.name;
      a.setAttribute('aria-label', '下载 ' + file.name);
      a.innerHTML = icon('download') + '<span>下载</span>';
      ops.append(a);
      if (file.mine || s.me.host)
        ops.append(action(
            'trash', '停止共享',
            () => modal(
                '停止共享此文件？',
                '“' + file.name + '”将从列表移除，主机上已保存的副本和已下载的文件会保留。', '停止共享',
                async () => {
                  await api('remove', {id: file.id});
                  await poll();
                  toast('已停止共享')
                },
                true),
            'remove'));
      info.append(title, meta);
      row.append(tile(file.name), info, ops);
      fragment.append(row)
    }
    $('rows').append(fragment)
  }
  $('find').onclick = () => {
    if (!$('searchbox').hidden) return $('closed').click();
    $('searchbox').hidden = false;
    $('keyword').focus()
  };
  $('closed').onclick = () => {
    $('keyword').value = '';
    $('searchbox').hidden = true;
    renderFiles()
  };
  $('keyword').oninput = renderFiles;
  document.querySelectorAll('[data-filter]').forEach(el => el.onclick = () => {
    filter = el.dataset.filter;
    renderFiles()
  });
  $('refresh').onclick = async () => {
    await poll();
    if (!$('net').classList.contains('out')) toast('文件列表已更新')
  };
  $('folder').onclick = () => api('folder', {}).catch(e => toast(e.message));
  $('rekey').onclick = () => modal(
      '更换连接码？',
      '旧的二维码和连接码将立即失效。其他设备会断开，未完成的上传会取消，已收到的文件保留。',
      '换码并断开', async () => {
        await api('rekey', {});
        await poll();
        toast('连接码已更新')
      });
  $('exit').onclick = () => {
    const h = s.me.host;
    modal(
        h ? '结束本次互传？' : '退出本次互传？',
        h ? '服务会停止，所有设备将断开。已收到的文件会保留在近传收件箱。' :
            '未完成的上传会取消，已发送的文件仍可供其他设备下载。',
        h ? '结束互传' : '退出互传', async () => {
          await api(h ? 'stop' : 'leave', {});
          resetJobs();
          if (h)
            message(
                '互传已结束',
                '已接收的文件保存在程序旁的“近传收件箱”中。再次互传时，双击 Lanlet.exe 即可。');
          else
            joinPage('已退出本次互传。')
        }, true)
  };
  $('help').onclick = () => {
    const help = node('div');
    help.innerHTML =
        '<p><b>如何连接</b><br>两台设备连到同一个局域网。用相机扫码，或在浏览器地址栏中输入主机显示的短网址，再填 6 位连接码。若浏览器跳转搜索，请在网址前加 http:// 。复制地址时不会附带连接码。</p><p><b>文件保存在哪里</b><br>发送的文件会复制到主机程序旁的“近传收件箱”。其他设备点击下载，使用各自浏览器的下载目录。重名文件自动编号。停止共享和退出不会删除已保存的文件。</p><p><b>无法打开页面</b><br>短网址依赖局域网的 mDNS 支持。点“用 IP”切换成数字地址，优先选主机的 Wi-Fi 地址。确认两端不在访客网络，且 Windows 防火墙允许近传通过受信任的专用网络。更换网络后需退出并重开近传。</p><p><b>注意隐私</b><br>本工具用 HTTP 明文传输，连接码只控制加入权限。仅在可信网络中使用，所有加入的设备都能查看本次共享的文件。请勿打开来历不明的程序。</p><p>关闭网页不会退出主机服务。可从 Windows 托盘重新打开或结束互传。</p><a href="/licenses.txt" target="_blank" rel="noopener">开源组件许可</a>';
    modal('使用说明', help, '知道了')
  };
  let jobs = [], pumping = false;
  function resetJobs() {
    for (const job of jobs) {
      job.cancelled = true;
      job.xhr?.abort()
    }
    jobs = [];
    $('jobs').replaceChildren();
    queueInfo()
  }
  function queueInfo() {
    $('queue').hidden = jobs.length === 0;
    $('qcount').textContent = jobs.length;
  }
  function removeJob(job) {
    job.cancelled = true;
    job.xhr?.abort();
    job.row.remove();
    jobs = jobs.filter(j => j !== job);
    queueInfo()
  }
  function cancel(job) {
    if (job.id) api('cancel', {id: job.id}).catch(() => {});
    removeJob(job)
  }
  $('stopall').onclick = () => jobs.slice().forEach(cancel);
  function add(files) {
    if (phase !== 'in') return;
    for (let file of files) {
      const row = node('div', 'row'), info = node('div', 'fileinfo'),
            name = node('div', 'name', file.name),
            sub = node('div', 'sub', '等待发送 · ' + pretty(file.size)), m = node('div', 'meter'),
            bar = node('i');
      let job = {
        file,
        row,
        sub,
        bar,
        id: null,
        offset: 0,
        xhr: null,
        paused: false,
        failed: false,
        cancelled: false
      };
      const toggle = action('pause', '暂停', () => {
        if (job.failed || job.paused) {
          job.failed = job.paused = false;
          job.row.classList.remove('failed');
          sub.textContent = '等待继续';
          btn(toggle, 'pause');
          toggle.setAttribute('aria-label', toggle.title = '暂停');
          pump()
        } else {
          job.paused = true;
          job.xhr?.abort();
          sub.textContent = '已暂停 · 请保持页面打开';
          btn(toggle, 'play');
          toggle.setAttribute('aria-label', toggle.title = '继续')
        }
      });
      job.toggle = toggle;
      m.append(bar);
      info.append(name, sub, m);
      let ops = node('div', 'flex rowactions');
      ops.append(toggle, action('x', '取消发送', () => cancel(job)));
      row.append(tile(file.name), info, ops);
      $('jobs').append(row);
      jobs.push(job)
    }
    queueInfo();
    pump()
  }
  function piece(job, end) {
    return new Promise((resolve, reject) => {
      let xhr = job.xhr = new XMLHttpRequest(), from = job.offset;
      xhr.open('POST', '/api/part/' + job.id + '/' + from);
      xhr.setRequestHeader('X-Jinchuan', '1');
      xhr.timeout = 180000;
      xhr.upload.onprogress = e => {
        if (job.cancelled || job.paused) return;
        const done = Math.min(job.file.size, from + e.loaded), ratio = done / job.file.size,
              elapsed = Math.max(0.25, (performance.now() - job.start) / 1000);
        job.bar.style.width = ratio * 100 + '%';
        job.sub.textContent = Math.floor(ratio * 100) + '% · ' + pretty(job.file.size) + ' · ' +
            pretty(Math.max(0, done - job.base) / elapsed) + '/s'
      };
      xhr.onabort = xhr.onerror = xhr.ontimeout = () => reject(err('连接中断，请继续发送'));
      xhr.onload = () => {
        try {
          const d = JSON.parse(xhr.responseText);
          if (xhr.status === 200)
            resolve(d.offset);
          else
            reject(err(d.error, xhr.status))
        } catch {
          reject(err('返回数据异常'))
        }
      };
      xhr.send(job.file.slice(from, end))
    })
  }
  async function send(j) {
    const file = j.file, inactive = () => j.cancelled || j.paused;
    j.sub.textContent = '正在准备…';
    if (!j.id) {
      let b = await api('begin', {name: file.name, size: file.size});
      j.id = b.id;
      if (j.cancelled) {
        api('cancel', {id: j.id}).catch(() => {});
        return
      }
    } else {
      j.offset = (await api('offset', {id: j.id})).offset
    }
    if (inactive()) return;
    j.start = performance.now();
    j.base = j.offset;
    let tries = 0;
    while (j.offset < file.size && !inactive()) {
      try {
        j.offset = await piece(j, Math.min(j.offset + s.chunk, file.size));
        tries = 0;
      } catch (e) {
        if (inactive()) return;
        if (++tries > 3 || e.status && e.status !== 409 && e.status < 500) throw e;
        j.sub.textContent = '正在重连… ' + tries + '/3';
        await new Promise(ok => setTimeout(ok, tries * 950));
        if (inactive()) return;
        j.offset = (await api('offset', {id: j.id})).offset;
      } finally {
        j.xhr = null
      }
    }
    if (inactive()) return;
    j.toggle.disabled = true;
    j.sub.textContent = '正在保存…';
    const result = await api('finish', {id: j.id});
    if (j.cancelled) return;
    removeJob(j);
    if (!jobs.length) toast('发送完成 · ' + result.name);
    await poll()
  }
  async function pump() {
    if (pumping) return;
    pumping = true;
    try {
      while (phase === 'in') {
        let j = jobs.find(j => !j.paused && !j.failed && !j.cancelled);
        if (!j) break;
        try {
          await send(j)
        } catch (e) {
          if (j.cancelled || j.paused) continue;
          if (e.status === 404) {
            j.id = null;
            j.offset = 0
          }
          j.failed = true;
          j.row.classList.add('failed');
          j.sub.textContent = e.message;
          j.sub.title = e.message;
          j.toggle.disabled = false;
          btn(j.toggle, 'rotate');
          j.toggle.setAttribute('aria-label', j.toggle.title = '重试')
        }
      }
    } finally {
      pumping = false
    }
  }
  $('choose').onclick = () => $('picker').click();
  $('picker').onchange = e => {
    add(Array.from(e.target.files));
    e.target.value = ''
  };
  $('text').onclick = () => {
    let body = node('div'), inp = node('textarea');
    inp.placeholder = '输入或粘贴需要分享的文字';
    inp.maxLength = 30000;
    body.append(inp, node('div', 'muted', '将保存为 TXT 文件，其他设备可直接查看和复制。'));
    modal('发送文字', body, '发送', () => {
      if (!inp.value.trim()) {
        toast('请先输入文字');
        return false
      }
      const n =
          '文字 ' + new Date().toLocaleTimeString('en-GB', {hour12: false}).replace(/:/g, '-') + '.txt';
      add([new File([inp.value], n, {type: 'text/plain;charset=utf-8'})])
    })
  };
  document.addEventListener('paste', e => {
    if (phase === 'in' && !popup && e.clipboardData?.files.length) {
      e.preventDefault();
      add(Array.from(e.clipboardData.files))
    }
  });
  let dragTimer;
  window.addEventListener('dragover', e => {
    if (!Array.from(e.dataTransfer.types).includes('Files')) return;
    e.preventDefault();
    if (phase === 'in' && !popup) {
      $('drag').hidden = false;
      clearTimeout(dragTimer);
      dragTimer = setTimeout(() => $('drag').hidden = true, 300)
    }
  });
  window.addEventListener('drop', e => {
    e.preventDefault();
    $('drag').hidden = true;
    if (phase === 'in' && !popup) add(Array.from(e.dataTransfer.files))
  });
  window.addEventListener('beforeunload', e => {
    if (jobs.length) {
      e.preventDefault();
      e.returnValue = ''
    }
  });
  async function enter(secret, code) {
    const name = $('alias').value.trim() || device[1];
    await api('join', {secret, code, kind: device[0], name});
    phase = 'starting';
    filter = 'all';
    $('keyword').value = '';
    cycle++;
    polling = false;
    await poll()
  }
  $('code').oninput = e => {
    e.target.value = e.target.value.replace(/\D/g, '').slice(0, 6).replace(/(\d{3})(\d)/, '$1 $2');
    $('joinmsg').textContent = ''
  };
  $('joinform').onsubmit = async e => {
    e.preventDefault();
    const code = $('code').value.replace(/\D/g, '');
    if (code.length !== 6) {
      $('joinmsg').textContent = '请输入完整的 6 位连接码';
      return
    }
    const button = e.target.querySelector('button');
    button.disabled = true;
    try {
      await enter('', code)
    } catch (ex) {
      $('joinmsg').textContent = ex.message
    } finally {
      button.disabled = false
    }
  };
  async function init() {
    const key = settings.get('host') || settings.get('join');
    if (key) {
      try {
        await enter(key, '')
      } catch (e) {
        joinPage(e.message)
      }
    } else
      await poll();
    setInterval(() => {
      if (phase === 'in') poll()
    }, 3500)
  }
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden && phase === 'in') poll()
  });
  window.addEventListener('hashchange', async () => {
    const params = new URLSearchParams(location.hash.slice(1)),
          secret = params.get('join') || params.get('host');
    if (!secret) return;
    history.replaceState(null, '', location.pathname);
    if (phase === 'in' && jobs.length) {
      toast('请先完成正在发送的文件');
      return
    }
    if (phase === 'in' && s?.me.host && params.has('join')) return;
    try {
      await enter(secret, '')
    } catch (e) {
      joinPage(e.message)
    }
  });
  init();
})();
