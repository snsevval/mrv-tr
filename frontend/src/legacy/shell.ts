// index.html gövde markup'ı (585-617) — birebir. Script bu elementleri bekler.
export const SHELL_HTML = `
<div class="proto-ribbon">Unofficial prototype — not an official government system and not affiliated with any authority.</div>

<header class="top" id="privHeader">
  <button class="navtoggle" aria-label="Main menu"><span></span></button>
  <div class="logo"><span class="mark"></span><b>MRV</b>-TR</div>
  <nav class="main" id="privNav"></nav>
  <div class="userbox">
    <div class="welcome" id="welcome"></div>
    <button class="hbtn split" id="menuBtn">Menu<i></i></button>
    <button class="hbtn" id="logoutBtn" aria-label="Logout"><span class="lbl">Logout</span><svg viewBox="0 0 24 24"><path d="M10 4H4v16h6M9 12h11M16 8l4 4-4 4"/></svg></button>
  </div>
</header>

<header class="top" id="pubHeader">
  <button class="navtoggle" aria-label="Main menu"><span></span></button>
  <div class="logo"><span class="mark"></span><b>MRV</b>-TR</div>
  <nav class="main" lang="en">
    <a href="#public/eumrv" data-pub="eumrv">
      <svg viewBox="0 0 24 24"><path fill="currentColor" stroke="none" d="M2 14h20l-3 5H5zM6 13l1.6-3.5h8.2L18 13zM9.5 9V6.5h3V9z"/></svg>EU MRV</a>
    <a href="#public/emission-report" data-pub="emission-report">
      <svg viewBox="0 0 24 24"><path d="M3 3v18h18"/><path d="M7 14l3.5-4 3 2.2 4.5-6"/></svg><span>CO<sub>2</sub> Emission Report</span></a>
    <a href="#public/register" data-pub="register">
      <svg viewBox="0 0 24 24"><rect x="4" y="4" width="16" height="16" rx="1"/><path d="M8 9h8M8 12.5h8M8 16h5"/></svg>Register</a>
    <a href="#public/faq" data-pub="faq">
      <svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M9.5 9.5a2.5 2.5 0 1 1 3.3 2.4c-.8.3-.8 1-.8 1.6M12 16.5v.2"/></svg>FAQ</a>
  </nav>
  <div class="userbox">
    <button class="hbtn" id="pubLogin" aria-label="Login"><span class="lbl">Login</span><svg viewBox="0 0 24 24"><path d="M14 4h6v16h-6M4 12h11M11 8l4 4-4 4"/></svg></button>
  </div>
</header>

<main id="view"></main>
<div class="toast" id="toast"></div>
`;
