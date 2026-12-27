(function () {
  "use strict";

  var sim = document.querySelector("[data-sim]");
  if (!sim) return;

  var isZh = (document.documentElement.lang || "").toLowerCase().indexOf("zh") === 0;
  var copy = isZh
    ? {
        active: "使用中",
        inactive: "选择此卡片即可修改",
        paused: "已暂停",
        leftPrimary: "物理右键为主键（左手模式）",
        rightPrimary: "物理左键为主键（右手模式）",
        pausedPrimary: "已交由 Windows 管理主键",
        trayLeft: "左手模式 · ",
        trayRight: "右手模式 · ",
        trayPaused: "已暂停 · Windows 控制"
      }
    : {
        active: "Active",
        inactive: "Select card to edit",
        paused: "Paused",
        leftPrimary: "Physical right button is primary (Left-handed)",
        rightPrimary: "Physical left button is primary (Right-handed)",
        pausedPrimary: "Windows controls the primary button",
        trayLeft: "Left-handed · ",
        trayRight: "Right-handed · ",
        trayPaused: "Paused · Windows control"
      };

  var state = {
    activeSlot: 0,
    paused: false,
    hands: ["left", "right"]
  };

  var slots = Array.prototype.slice.call(sim.querySelectorAll(".sim-slot"));
  var trayText = sim.querySelector("[data-tray-text]");
  var primaryLabel = sim.querySelector("[data-primary-label]");
  var pauseBtn = sim.querySelector("[data-pause-btn]");

  function render() {
    var activeHand = state.hands[state.activeSlot];
    sim.setAttribute("data-mode", activeHand);
    sim.setAttribute("data-paused", state.paused ? "true" : "false");
    pauseBtn.setAttribute("aria-pressed", state.paused ? "true" : "false");

    slots.forEach(function (slot, idx) {
      var isActive = !state.paused && idx === state.activeSlot;
      var hand = state.hands[idx];
      slot.setAttribute("data-active", isActive ? "true" : "false");
      slot.setAttribute("data-hand", hand);

      var stateEl = slot.querySelector("[data-slot-state]");
      if (stateEl) {
        stateEl.textContent = state.paused ? copy.paused : isActive ? copy.active : copy.inactive;
      }

      var buttons = slot.querySelectorAll(".hand-btn");
      Array.prototype.forEach.call(buttons, function (btn) {
        var side = btn.getAttribute("data-side");
        btn.setAttribute("aria-pressed", side === hand ? "true" : "false");
        btn.disabled = !isActive;
      });
    });

    var activeTitle = slots[state.activeSlot].getAttribute("data-name") || "";
    if (state.paused) {
      trayText.textContent = copy.trayPaused;
      primaryLabel.textContent = copy.pausedPrimary;
    } else if (activeHand === "left") {
      trayText.textContent = copy.trayLeft + activeTitle;
      primaryLabel.textContent = copy.leftPrimary;
    } else {
      trayText.textContent = copy.trayRight + activeTitle;
      primaryLabel.textContent = copy.rightPrimary;
    }
  }

  function activateSlot(idx) {
    if (state.paused || state.activeSlot === idx) return;
    state.activeSlot = idx;
    render();
  }

  slots.forEach(function (slot, idx) {
    slot.addEventListener("pointerenter", function (ev) {
      if (ev.pointerType === "mouse") activateSlot(idx);
    });
    slot.addEventListener("click", function () {
      activateSlot(idx);
    });
    slot.addEventListener("keydown", function (ev) {
      if (ev.key === "Enter" || ev.key === " ") {
        if (ev.target === slot) {
          ev.preventDefault();
          activateSlot(idx);
        }
      }
    });

    var buttons = slot.querySelectorAll(".hand-btn");
    Array.prototype.forEach.call(buttons, function (btn) {
      btn.addEventListener("click", function (ev) {
        ev.stopPropagation();
        if (state.paused || state.activeSlot !== idx) return;
        state.hands[idx] = btn.getAttribute("data-side");
        render();
      });
    });
  });

  pauseBtn.addEventListener("click", function () {
    state.paused = !state.paused;
    render();
  });

  sim.addEventListener("keydown", function (ev) {
    if (state.paused || ev.ctrlKey || ev.altKey || ev.metaKey) return;
    var key = ev.key.toLowerCase();
    if (key === "l") {
      state.hands[state.activeSlot] = "left";
      render();
    } else if (key === "r") {
      state.hands[state.activeSlot] = "right";
      render();
    }
  });

  render();
})();
