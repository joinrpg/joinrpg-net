// Виджет сетки ролей для внешних сайтов. jQuery не обязателен:
//   без jQuery: JoinRpgRoles.create('.joinrpg-api', { baseUrl: '...' });
//   с jQuery:   $('.joinrpg-api').joinrpgroles({ baseUrl: '...' });
function JoinRpgRoles(elem, settings) {
  this.el = elem.jquery ? elem[0] : elem;
  this._Settings = Object.assign({ dash: ' → ' }, settings);
  this.loadRoles(this.el.getAttribute('data-projectId'), this.el.getAttribute('data-locationId'));
}

// target — селектор, элемент или коллекция элементов.
// Если документ ещё загружается, виджеты создаются после его загрузки.
JoinRpgRoles.create = function (target, options) {
  var start = function () {
    var elements = typeof target === 'string' ? document.querySelectorAll(target)
      : target instanceof Element ? [target]
      : target;
    Array.from(elements).forEach(function (elem) {
      new JoinRpgRoles(elem, options);
    });
  };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
};

JoinRpgRoles.prototype.loadRoles = function (projectId, locationId) {
  var baseUrl = (this._Settings.baseUrl || '').toLowerCase().trim();
  var defaultDomains = ['http://joinrpg.ru', 'https://joinrpg.ru', 'http://joinrpg.ru/', 'https://joinrpg.ru/'];

  var url = (defaultDomains.includes(baseUrl) || !this._Settings.baseUrl)
    ? 'https://joinrpg.ru/'
    : this._Settings.baseUrl;

  url = url[url.length - 1] != '/' ? url + '/' : url;
  fetch(url + projectId + '/roles/' + locationId + '/indexjson')
    .then(function (response) {
      if (!response.ok) {
        throw new Error('HTTP ' + response.status);
      }
      return response.json();
    })
    .then(function (data) {
      if (!this._destroyed) {
        this.drawRoles(this.parseData(data));
      }
    }.bind(this), function () {
      alert('Не удалось загрузить ролевку');
    });
};

JoinRpgRoles.prototype.parseData = function (data) {
  var res = [];
  var groupHash = {};
  for (var i = 0; i < data.Groups.length; i++) {
    var group = data.Groups[i],
        parentId = group.PathIds.length > 0 ? group.PathIds[group.DeepLevel - 1] : undefined,
        parent = parentId ? groupHash[parentId] : null;
    if (parent === null) {
      res.push(group);
    } else if (parent !== undefined) {
      parent.childGroups = parent.childGroups || [];
      parent.childGroups.push(group);
    }
    groupHash[group.CharacterGroupId] = group;
  }
  return res;
};

JoinRpgRoles.prototype.drawRoles = function (roles) {
  var table = document.createElement('table');
  table.className = 'joinrpg-roles-table';
  var body = table.createTBody();
  this.el.textContent = '';
  this.el.appendChild(table);
  for (var i = 0; i < roles.length; i++) {
    this.appendGroup(body, roles[i]);
  }
};

JoinRpgRoles.prototype.destroy = function () {
  this._destroyed = true;
  this.el.textContent = '';
};

JoinRpgRoles.prototype.appendCell = function (row, className, html, colSpan) {
  var cell = row.insertCell();
  if (colSpan) {
    cell.colSpan = colSpan;
  }
  cell.className = className;
  cell.innerHTML = html || '';
};

JoinRpgRoles.prototype.appendGroup = function (block, group) {
  var header = block.insertRow(),
      directClaim = '';
  if (group.CanAddDirectClaim && group.DirectClaimsCount != 0) {
    directClaim = '<a href="' + group.DirectClaimLink + '">' + this.getVacanciesText(group.DirectClaimsCount) + '<br/>Заявиться в регион</a>';
  }
  this.appendCell(header, 'joinrpg-roles-location-header', group.Path.join(this._Settings.dash) + this._Settings.dash + group.Name, 2);
  this.appendCell(header, 'joinrpg-roles-directclaim', directClaim);
  if (group.Description) {
    this.appendCell(block.insertRow(), 'joinrpg-roles-location-description', group.Description, 3);
  }
  this.appendCharacters(block, group.Characters);
  if (group.childGroups) {
    for (var i = 0; i < group.childGroups.length; i++) {
      this.appendGroup(block, group.childGroups[i]);
    }
  }
};

JoinRpgRoles.prototype.appendCharacters = function (block, characters) {
  for (var i = 0; i < characters.length; i++) {
    var row = block.insertRow(),
        character = characters[i];
    this.appendCell(row, 'joinrpg-role', '<a href="' + character.CharacterLink + '">' + character.CharacterName + '</a> ');
    this.appendCell(row, 'joinrpg-description', character.Description);
    this.appendCell(row, 'joinrpg-application', character.PlayerLink != null
      ? '<a href="' + character.PlayerLink + '">' + character.PlayerName + '</a> '
      : ' ' +
        (character.ActiveClaimsCount > 0 ? '<span class="already-claimed">Подано заявок: ' + character.ActiveClaimsCount + '</span><br>' : '') +
        (character.ClaimLink ? ' <a href="' + character.ClaimLink + '" class="joinrpg-claim-btn">Заявиться</a>' : ''));
  }
};

JoinRpgRoles.prototype.getVacanciesText = function (number) {
  var abs = number % 10;
  if (number == -1) {
    return 'Есть вакансии. ';
  }
  else if (number == 0) {
    return 'Нет вакансий';
  }
  else if ([0, 5, 6, 7, 8, 9].indexOf(abs) >= 0 || (number >= 11 && number <= 19)) {
    return number + ' вакансий. ';
  }
  else if (abs == 1) {
    return number + ' вакансия. ';
  }
  else if ([2, 3, 4].indexOf(abs) >= 0) {
    return number + ' вакансии. ';
  }
  return '';
};

// Плагин для сайтов, где jQuery подключён раньше этого скрипта.
if (window.jQuery) {
  (function ($) {
    $.fn.joinrpgroles = function (method) {
      if (method === 'destroy') {
        return this.each(function () {
          var control = $(this).data('control');
          if (control) {
            control.destroy();
            $(this).removeData('control');
          }
        });
      }

      if (typeof method === 'string' && method !== 'create') {
        $.error('Метод с именем ' + method + ' не существует для jQuery.JoinRpgRoles');
      }

      var options = method === 'create' ? arguments[1] : method;
      return this.each(function () {
        $(this).data('control', new JoinRpgRoles(this, options));
      });
    };
  }(window.jQuery));
}
