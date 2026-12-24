export async function request(path, method = 'GET', body) {
  const response = await fetch('/admin/api/' + path, {
    method, cache: 'no-store',
    ...(body && { headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) }),
  });
  const result = await response.json().catch(() => null);
  if (!response.ok || !result) throw Object.assign(
    Error(result?.error || '暂时无法连接后台，请稍后重试。'), { status: response.status });
  return result;
}

export function bindLogin(onSuccess) {
  const password = document.querySelector('#password');
  const reveal = document.querySelector('#reveal');
  const enter = document.querySelector('#enter');
  const error = document.querySelector('#loginError');
  function visible(on) {
    password.type = on ? 'text' : 'password';
    reveal.setAttribute('aria-pressed', String(on));
    reveal.setAttribute('aria-label', on ? '隐藏密码' : '显示密码');
  }
  reveal.onclick = () => visible(password.type === 'password');
  password.oninput = () => { error.textContent = ''; };
  document.querySelector('#login').onsubmit = async event => {
    event.preventDefault();
    if (enter.disabled) return;
    enter.disabled = true;
    const label = enter.querySelector('span');
    label.textContent = '登录中…';
    error.textContent = '';
    try {
      await request('login', 'POST', { password: password.value });
      password.value = '';
      visible(false);
      onSuccess();
    } catch (problem) {
      error.textContent = problem.status ? problem.message : '网络连接失败，请重试。';
      password.focus();
      password.select();
    } finally {
      label.textContent = '登录后台';
      enter.disabled = false;
    }
  };
}

if (document.body.classList.contains('login-page')) bindLogin(() => location.reload());
