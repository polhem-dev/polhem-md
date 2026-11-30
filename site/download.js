// Points out the downloads for the visitor's system. The page works the same without it.
(function () {
  var platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || '';
  var systems = [['mac', /mac/i], ['windows', /win/i], ['linux', /linux/i]];
  for (var i = 0; i < systems.length; i++) {
    if (systems[i][1].test(platform)) {
      var card = document.querySelector('.download[data-os="' + systems[i][0] + '"]');
      if (card) {
        card.classList.add('yours');
      }
      return;
    }
  }
})();
