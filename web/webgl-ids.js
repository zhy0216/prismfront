// Linked into the game runtime by emcc --post-js. Godot recreates these objects
// every frame. Emscripten clears deleted slots but keeps growing all three tables
// with one shared counter (emscripten-core/emscripten#22425).
(function recycleWebGLIds(gl) {
  const fresh = gl.getNewId.bind(gl);
  const pools = new Map();
  for (const table of [gl.buffers, gl.vaos, gl.syncs]) {
    pools.set(table, { ids: [], cursor: 0 });
  }

  gl.getNewId = table => {
    const pool = pools.get(table);
    if (!pool) return fresh(table);

    // Null padding can belong to another table. Only revisit IDs we obtained
    // for this table, starting after the previous hit. The caller installs the
    // new object synchronously and glDelete* sets its slot back to null.
    const ids = pool.ids;
    for (let i = 0; i < ids.length; i++) {
      if (pool.cursor === ids.length) pool.cursor = 0;
      const id = ids[pool.cursor++];
      if (table[id] === null) return id;
    }

    const id = fresh(table);
    ids.push(id);
    return id;
  };
})(GL);
