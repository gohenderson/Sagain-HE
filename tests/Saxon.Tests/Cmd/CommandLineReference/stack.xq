declare namespace f = "http://example.com/f";
declare variable $catch external := 'no';
declare function f:f($n) {
  if ($n gt 0) then 1 + f:f($n - 1) else 1 + error(QName('http://example.com/', 'E03'), 'Failed at ' || $n)
};
if ($catch = 'yes')
then try { f:f(2) } catch * { <caught code="{$err:code}">{$err:stack-trace}</caught> }
else <r>{f:f(2)}</r>
