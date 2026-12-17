/* eslint-disable no-console */
/*
 * Node.js contract harness for the WebGL IDBFS bridge.
 * Run from the repository root:
 *   node UnityPort/Tests/WebGLPersistentStorageHarness.js
 */
"use strict";

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import vm from "node:vm";

const __dirname = dirname(fileURLToPath(import.meta.url));
const bridgePath = join(
  __dirname,
  "..",
  "Assets",
  "Plugins",
  "WebGL",
  "CommonspolyPersistentStorage.jslib"
);
const source = readFileSync(bridgePath, "utf8");

function createRuntime(fileSystem) {
  const pendingSyncs = [];
  const notifications = [];
  const library = {};
  const sandbox = {
    LibraryManager: { library },
    mergeInto(target, sourceLibrary) {
      Object.assign(target, sourceLibrary);
    },
    UTF8ToString(value) {
      return value;
    },
    SendMessage(objectName, methodName, message) {
      notifications.push({ objectName, methodName, message });
    },
    console: {
      error() {}
    }
  };

  if (fileSystem !== undefined)
    sandbox.FS = fileSystem;

  vm.runInNewContext(source, sandbox, {
    filename: "CommonspolyPersistentStorage.jslib"
  });

  return { library, pendingSyncs, notifications, sandbox };
}

function testStartupPopulateRunsBeforeQueuedFlush() {
  const calls = [];
  const runtime = createRuntime({
    syncfs(populate, callback) {
      calls.push({ populate, callback });
    }
  });

  runtime.library.CommonspolyInitializePersistentFs("MainMenu");
  runtime.library.CommonspolySyncPersistentFs("Gameplay");

  assert.equal(calls.length, 1, "flush must wait for initial IndexedDB population");
  assert.equal(calls[0].populate, true);

  calls[0].callback(null);
  assert.equal(runtime.notifications.length, 1);
  assert.equal(runtime.notifications[0].objectName, "MainMenu");
  assert.equal(runtime.notifications[0].methodName, "OnWebGlStorageInitComplete");
  assert.equal(runtime.notifications[0].message, "");

  assert.equal(calls.length, 2);
  assert.equal(calls[1].populate, false);
  calls[1].callback(null);

  assert.equal(runtime.notifications.length, 2);
  assert.equal(runtime.notifications[1].objectName, "Gameplay");
  assert.equal(runtime.notifications[1].methodName, "OnWebGlStorageSyncComplete");
  assert.equal(runtime.notifications[1].message, "");
}

function testErrorsAreReportedAndQueueContinues() {
  const calls = [];
  const runtime = createRuntime({
    syncfs(populate, callback) {
      calls.push({ populate, callback });
    }
  });

  runtime.library.CommonspolyInitializePersistentFs("Menu");
  runtime.library.CommonspolySyncPersistentFs("Session");

  calls[0].callback(new Error("quota denied"));
  assert.equal(
    runtime.notifications[0].message,
    "INDEXEDDB_INIT_FAILED:quota denied"
  );
  assert.equal(calls.length, 2, "a failed populate must not strand queued flushes");
  calls[1].callback(new Error("storage full"));
  assert.equal(
    runtime.notifications[1].message,
    "INDEXEDDB_SYNC_FAILED:storage full"
  );
}

function testUnavailableFilesystemReportsInitializationError() {
  const runtime = createRuntime(undefined);
  runtime.library.CommonspolyInitializePersistentFs("Menu");

  assert.equal(runtime.notifications.length, 1);
  assert.equal(runtime.notifications[0].objectName, "Menu");
  assert.equal(runtime.notifications[0].methodName, "OnWebGlStorageInitComplete");
  assert.equal(runtime.notifications[0].message, "IDBFS_SYNC_UNAVAILABLE");
}

function testSynchronousFailureDoesNotStrandFollowingOperation() {
  const calls = [];
  const runtime = createRuntime({
    syncfs(populate, callback) {
      calls.push({ populate, callback });
      if (populate)
        throw new Error("syncfs unavailable");
    }
  });

  runtime.library.CommonspolyInitializePersistentFs("Menu");
  assert.equal(
    runtime.notifications[0].message,
    "INDEXEDDB_INIT_START_FAILED:syncfs unavailable"
  );

  runtime.library.CommonspolySyncPersistentFs("Session");
  assert.equal(calls.length, 2);
  assert.equal(calls[1].populate, false);
}

const tests = [
  testStartupPopulateRunsBeforeQueuedFlush,
  testErrorsAreReportedAndQueueContinues,
  testUnavailableFilesystemReportsInitializationError,
  testSynchronousFailureDoesNotStrandFollowingOperation
];

for (const test of tests) {
  test();
  process.stdout.write("PASS " + test.name + "\n");
}

process.stdout.write("Passed " + tests.length + " WebGL storage bridge checks.\n");
