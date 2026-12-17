mergeInto(LibraryManager.library, {
  CommonspolySyncPersistentFs: function (callbackObjectNamePtr) {
    var callbackObjectName = UTF8ToString(callbackObjectNamePtr);

    function notify(message) {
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

    try {
      if (typeof FS === "undefined" || typeof FS.syncfs !== "function") {
        notify("IDBFS_SYNC_UNAVAILABLE");
        return;
      }

      // IDBFS writes are asynchronous. The callback confirms that pending
      // persistentDataPath changes have been committed to browser IndexedDB.
      FS.syncfs(false, function (error) {
        if (error) {
          notify("INDEXEDDB_SYNC_FAILED:" + String(error.message || error));
          return;
        }
        notify("");
      });
    } catch (error) {
      notify("INDEXEDDB_SYNC_START_FAILED:" + String(error.message || error));
    }
  }
});
