// Points out the downloads for the visitor's system. The page works the same without it.
(function () {
  const platform = navigator.userAgentData?.platform || navigator.platform || '';
  const systems = [['mac', /mac/i], ['windows', /win/i], ['linux', /linux/i]];
  for (const [os, pattern] of systems) {
    if (pattern.test(platform)) {
      document.querySelector(`.download[data-os="${os}"]`)?.classList.add('yours');
      return;
    }
  }
})();
