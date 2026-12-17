var CommonspolyPersistentFsSyncRunning = false;
var CommonspolyPersistentFsSyncWaiters = [];

function CommonspolyNotifyStorageSync(callbackObjectName, message) {
  try {
    SendMessage(
      callbackObjectName,
      "OnWebGlStorageSyncComplete",
      message || ""
    );
  } catch (callbackError) {
    console.error("Commonspoly: could not notify Unity about storage sync", callbackError);
  }
}

function CommonspolyRunPersistentFsSync() {
  if (CommonspolyPersistentFsSyncRunning || CommonspolyPersistentFsSyncWaiters.length === 0) {
    return;
  }

  CommonspolyPersistentFsSyncRunning = true;
  // Freeze this batch: requests arriving during a sync are handled by the next one.
  var activeWaiters = CommonspolyPersistentFsSyncWaiters.splice(
    0,
    CommonspolyPersistentFsSyncWaiters.length
  );

  try {
    if (typeof FS === "undefined" || typeof FS.syncfs !== "function") {
      activeWaiters.forEach(function (name) {
        CommonspolyNotifyStorageSync(name, "IDBFS_SYNC_UNAVAILABLE");
      });
      CommonspolyPersistentFsSyncRunning = false;
      CommonspolyRunPersistentFsSync();
      return;
    }

    FS.syncfs(false, function (error) {
      var message = error
        ? "INDEXEDDB_SYNC_FAILED:" + String(error.message || error)
        : "";

      activeWaiters.forEach(function (name) {
        CommonspolyNotifyStorageSync(name, message);
      });

      CommonspolyPersistentFsSyncRunning = false;
      CommonspolyRunPersistentFsSync();
    });
  } catch (error) {
    var message = "INDEXEDDB_SYNC_START_FAILED:" + String(error.message || error);
    activeWaiters.forEach(function (name) {
      CommonspolyNotifyStorageSync(name, message);
    });
    CommonspolyPersistentFsSyncRunning = false;
    CommonspolyRunPersistentFsSync();
  }
}

mergeInto(LibraryManager.library, {
  CommonspolySyncPersistentFs: function (callbackObjectNamePtr) {
    var callbackObjectName = UTF8ToString(callbackObjectNamePtr);
    CommonspolyPersistentFsSyncWaiters.push(callbackObjectName);
    CommonspolyRunPersistentFsSync();
  }
});
