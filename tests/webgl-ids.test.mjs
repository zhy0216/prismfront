import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const postJs = new vm.Script(readFileSync(new URL('../web/webgl-ids.js', import.meta.url), 'utf8'));

function runtime() {
  const GL = {
    counter: 1, buffers: [], vaos: [], syncs: [], textures: [],
    // Emscripten pads each table with null up to the next shared ID.
    getNewId(table) {
      const id = this.counter++;
      while (table.length < id) table.push(null);
      return id;
    },
  };
  postJs.runInNewContext({ GL });
  return GL;
}

function create(gl, table) {
  const id = gl.getNewId(table);
  assert.ok(id > 0 && table[id] == null, 'overwriting a live or reserved handle');
  table[id] = { name: id };
  return id;
}

test('WebGL IDs stay with the table that issued them, even across null padding', () => {
  const gl = runtime();
  const texture = create(gl, gl.textures);
  const buffer = create(gl, gl.buffers);
  const vao = create(gl, gl.vaos);
  const sync = create(gl, gl.syncs);
  assert.equal(new Set([texture, buffer, vao, sync]).size, 4);
  gl.buffers[buffer] = null;
  gl.vaos[vao] = null;
  gl.syncs[sync] = null;
  gl.textures[texture] = null;
  assert.equal(create(gl, gl.syncs), sync);
  assert.equal(create(gl, gl.vaos), vao);
  assert.equal(create(gl, gl.buffers), buffer);
  assert.notEqual(create(gl, gl.textures), texture, 'other tables use the original allocator');
});

test('a single deletion can be reused only once, without displacing live objects', () => {
  const gl = runtime();
  const ids = Array.from({ length: 8 }, () => create(gl, gl.buffers));
  const original = gl.buffers.slice();
  for (const i of [5, 1, 7, 0, 1]) {
    const id = ids[i];
    gl.buffers[id] = null;
    assert.equal(create(gl, gl.buffers), id);
    original[id] = gl.buffers[id];
    assert.deepEqual(gl.buffers, original);
  }
  assert.ok(create(gl, gl.buffers) > ids.at(-1));
});

test('repeated puzzle frames stop growing all three WebGL tables after warmup', () => {
  const gl = runtime();
  // Measured per-frame churn on the puzzle catalogue, with four fences in flight.
  const buffers = Array.from({ length: 643 }, () => create(gl, gl.buffers));
  const vaos = Array.from({ length: 425 }, () => create(gl, gl.vaos));
  const fences = Array.from({ length: 4 }, () => create(gl, gl.syncs));
  const sizes = () => [gl.counter, gl.buffers.length, gl.vaos.length, gl.syncs.length];
  const initial = sizes();
  for (let frame = 0; frame < 300; frame++) {
    for (const id of buffers) gl.buffers[id] = null;
    for (const id of vaos) gl.vaos[id] = null;
    const index = frame % fences.length;
    gl.syncs[fences[index]] = null;
    for (let i = 0; i < buffers.length; i++) buffers[i] = create(gl, gl.buffers);
    for (let i = 0; i < vaos.length; i++) vaos[i] = create(gl, gl.vaos);
    fences[index] = create(gl, gl.syncs);
  }
  assert.deepEqual(sizes(), initial);
});
