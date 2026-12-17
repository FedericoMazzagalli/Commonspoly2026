var CommonspolyPersistentFsSyncRunning = false;
var CommonspolyPersistentFsSyncQueue = [];

function CommonspolyNotifyStorage(callbackObjectName, methodName, message) {
  try {
    SendMessage(
      callbackObjectName,
      methodName,
      message || ""
    );
  } catch (callbackError) {
    console.error("Commonspoly: could not notify Unity about storage synchronization", callbackError);
  }
}

function CommonspolyRunPersistentFsSync() {
  if (CommonspolyPersistentFsSyncRunning || CommonspolyPersistentFsSyncQueue.length === 0) {
    return;
  }

  CommonspolyPersistentFsSyncRunning = true;
  // Keep populate and flush operations ordered; never run IDBFS syncs concurrently.
  var firstRequest = CommonspolyPersistentFsSyncQueue.shift();
  var activeWaiters = [firstRequest];
  while (
    CommonspolyPersistentFsSyncQueue.length > 0 &&
    CommonspolyPersistentFsSyncQueue[0].populate === firstRequest.populate
  ) {
    activeWaiters.push(CommonspolyPersistentFsSyncQueue.shift());
  }

  function completeAll(message) {
    activeWaiters.forEach(function (request) {
      CommonspolyNotifyStorage(
        request.callbackObjectName,
        request.callbackMethod,
        message
      );
    });
    CommonspolyPersistentFsSyncRunning = false;
    CommonspolyRunPersistentFsSync();
  }

  try {
    if (typeof FS === "undefined" || typeof FS.syncfs !== "function") {
      completeAll("IDBFS_SYNC_UNAVAILABLE");
      return;
    }

    // populate=true restores IndexedDB into the in-memory filesystem at startup.
    // populate=false persists the in-memory filesystem after a save.
    FS.syncfs(firstRequest.populate, function (error) {
      var message = error
        ? (firstRequest.populate ? "INDEXEDDB_INIT_FAILED:" : "INDEXEDDB_SYNC_FAILED:") +
          String(error.message || error)
        : "";
      completeAll(message);
    });
  } catch (error) {
    var prefix = firstRequest.populate
      ? "INDEXEDDB_INIT_START_FAILED:"
      : "INDEXEDDB_SYNC_START_FAILED:";
    completeAll(prefix + String(error.message || error));
  }
}

function CommonspolyQueuePersistentFsSync(callbackObjectName, callbackMethod, populate) {
  CommonspolyPersistentFsSyncQueue.push({
    callbackObjectName: callbackObjectName,
    callbackMethod: callbackMethod,
    populate: populate
  });
  CommonspolyRunPersistentFsSync();
}

mergeInto(LibraryManager.library, {
  CommonspolyInitializePersistentFs: function (callbackObjectNamePtr) {
    var callbackObjectName = UTF8ToString(callbackObjectNamePtr);
    CommonspolyQueuePersistentFsSync(
      callbackObjectName,
      "OnWebGlStorageInitComplete",
      true
    );
  },

  CommonspolySyncPersistentFs: function (callbackObjectNamePtr) {
    var callbackObjectName = UTF8ToString(callbackObjectNamePtr);
    CommonspolyQueuePersistentFsSync(
      callbackObjectName,
      "OnWebGlStorageSyncComplete",
      false
    );
  }
});
