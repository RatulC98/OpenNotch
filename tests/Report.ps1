param([string]$Samples=(Join-Path $PSScriptRoot '../preview'),[string]$To=(Join-Path $PSScriptRoot '../Performance.html'))
$ErrorActionPreference='Stop'
$data=@{}
foreach($kind in 'idle','media','stress','motion'){
 $rows=Import-Csv (Join-Path $Samples "$kind.csv")
 $data[$kind]=@($rows|Where-Object {$kind -in 'stress','motion' -or $_.Phase -eq 'Measure'})
}
if($data.idle.Count -ne 60 -or $data.media.Count -ne 18){throw 'Need complete 60 and 18 sample measurement sets'}
$json=($data|ConvertTo-Json -Depth 4 -Compress).Replace('<','\u003c')
$html=@'
<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>OpenNotch 0.4 · Pilot measurements</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f4f7f7;color:#18262b;font:16px/1.55 system-ui,sans-serif}main{max-width:1040px;margin:auto;padding:3vw}
header{background:#10181e;color:#fff;border-radius:24px;padding:32px 4%;margin-bottom:24px}h1{font-size:clamp(30px,4vw,50px);letter-spacing:-.04em;line-height:1.09;margin:15px 0}header p{color:#ccdadf;max-width:740px;margin:10px 0 0}small{font-size:12px;letter-spacing:.12em;font-weight:700;color:#74f1c4}
section{padding:24px 4%;border-radius:18px;background:white;border:1px solid #dfe7e8;margin-bottom:20px}h2{font-size:21px;margin:0 0 12px}p{color:#43565d;margin:8px 0}
button,select{font:inherit;background:white;border:1px solid #9cb0b4;border-radius:9px;padding:6px 12px;color:#15282d;cursor:pointer}button[aria-pressed=true]{background:#163c37;color:#fff;border-color:#163c37}
.row{display:flex;gap:10px;align-items:center;flex-wrap:wrap}select{margin-left:auto}.grid{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;margin:24px 0}
b{font-weight:650}strong{font-size:clamp(21px,3.5vw,36px);letter-spacing:-.035em;display:block;line-height:1.3}
label,.note{font-size:14px;color:#4a6065}svg{width:100%;display:block}table{width:100%;border-collapse:collapse;font-size:14px}
th,td{text-align:right;padding:10px 5px;border-bottom:1px solid #dce4e5;font-variant-numeric:tabular-nums}th:first-child,td:first-child{text-align:left}
.meter{background:#e9eeee;height:11px;border-radius:6px;position:relative;margin:5px 0 15px}.meter div{height:100%;background:#16856a;border-radius:6px}.meter:after{content:"";position:absolute;left:34.2857%;top:-3px;bottom:-3px;width:2px;background:#a35010}.spread{display:flex;justify-content:space-between}
@media(max-width:640px){.grid{grid-template-columns:1fr 1fr}select{margin:0}main{padding:12px}table{font-size:12px}section{overflow:auto}button{font-size:14px}}
</style></head><body><main>
<header><small>OPENNOTCH &nbsp; / &nbsp; 0.4.0 &nbsp; / &nbsp; WINDOWS X64</small><h1>Memory and responsiveness</h1>
<p>Two idle measurements on the same PC, plus an accelerated test of the island. The 120 MiB target applies to idle use. Opening settings and repeatedly expanding the island took more memory.</p></header>
<section><h2>Working set</h2><div id="bars"></div><p class="note">The orange line marks 120 MiB. The 0.3 reading was a single snapshot before upgrading. The other readings are means. Uptime and player activity varied, so the figures describe this desktop rather than a controlled comparison of each optimization.</p></section>
<section><div class="row"><button id="a" aria-pressed="true">Fullscreen idle</button><button id="b" aria-pressed="false">Media enabled</button><button id="c" aria-pressed="false">Stress</button>
<select aria-label="Performance metric" id="metric"><option value="WorkingMiB">Working set · MiB</option><option value="PrivateMiB">Private bytes · MiB</option><option value="Handles">Handles</option><option value="GDI">GDI objects</option><option value="USER">USER objects</option></select></div>
<div class="grid" id="stats"></div><svg id="chart" role="img" viewBox="0 0 800 224"></svg>
<p id="details"></p><p class="note" id="cpu"></p>
<table><thead><tr><th>Metric</th><th>First</th><th>Low</th><th>High</th><th>Last</th></tr></thead><tbody id="summary"></tbody></table>
</section>
<section><h2>Motion and reliability</h2><p id="motion"></p>
<p>The separate 1,000-cycle test applied final sizes directly, with a 100-cycle warm-up. It checked the native window region during the first 100 measured cycles. These tests used an offscreen window. They do not measure display latency, physical clicks or GPU utilization.</p>
<p><b>62 checks passed.</b> These include simulated startup interruption, settings recovery, media source selection, UI Automation names, focus checks and event replay. A physical accessibility review and a fresh-account MSIX installation are still pending.</p>
<p class="note">The eight-hour counter log is separate. It is complete only when its last row says Complete. This report uses fixed local data and does not contact any external service.</p></section></main>
<script>
const data=DATA_HERE;
const $=id=>document.getElementById(id),avg=x=>x.reduce((a,b)=>a+b,0)/x.length,fmt=x=>x.toFixed(2),num=(rows,key)=>rows.map(r=>Number(r[key]));
const bars=[['0.3 before upgrade',343191552/1048576],['0.4 fullscreen idle',avg(num(data.idle,'WorkingMiB'))],['0.4 media enabled',avg(num(data.media,'WorkingMiB'))]];
$('bars').innerHTML=bars.map(([label,v],i)=>'<div class="spread"><b>'+label+'</b><span>'+fmt(v)+' MiB</span></div><div class="meter"><div style="width:'+v/3.5+'%;background:'+(i?'#16856a':'#75858d')+'"></div></div>').join('');
const times=num(data.motion,'FirstUpdateMs').sort((a,b)=>a-b);
$('motion').textContent='Across 100 full animated cycles, 95% of first layout updates took '+times[Math.ceil(.95*times.length)-1].toFixed(1)+' ms or less. The slowest took '+fmt(times.at(-1))+' ms. These are dispatcher measurements, not physical screen presentation times.';
let mode='idle';
function show(which){
mode=which;
const rows=data[mode],k=$('metric').value,values=num(rows,k),lo=Math.min(...values),hi=Math.max(...values);
['idle','media','stress'].forEach((name,i)=>$('abc'[i]).setAttribute('aria-pressed',mode===name));
$('stats').innerHTML=[['Mean',avg(values)],['Peak',hi],['End − start',values.at(-1)-values[0]]].map(([s,v])=>'<div><label>'+s+'</label><strong>'+fmt(v)+'</strong></div>').join('');
let min=Math.max(0,Math.floor(lo-2)),max=Math.ceil(hi+2),y=v=>175-(v-min)*150/(max-min),x=i=>68+695*i/(values.length-1);
let svg='';
for(let i=0;i<=4;i++){let v=min+(max-min)*i/4;svg+='<path stroke="#dae4e6" d="M68 '+y(v)+'H763"/><text x="59" y="'+(y(v)+5)+'" text-anchor="end">'+Number(v.toFixed(2))+'</text>'}
svg+='<polyline fill="none" stroke="#16856a" stroke-width="3" points="'+values.map((v,i)=>x(i)+','+y(v)).join(' ')+'"/>';
values.forEach((v,i)=>{svg+='<circle cx="'+x(i)+'" cy="'+y(v)+'" r="3.4" fill="#0a6b58"><title>Sample '+(i+1)+' · '+fmt(v)+'</title></circle>'});
svg+='<text x="68" y="205">First sample</text><text x="763" y="205" text-anchor="end">Sample '+rows.length+'</text>';
$('chart').innerHTML=svg;$('chart').setAttribute('aria-label',$('metric').selectedOptions[0].text+' range '+lo+' to '+hi);
$('details').textContent={idle:'Released app, five minutes of warm-up and ten minutes sampled every ten seconds. A fullscreen foreground window suppressed the island and suspended media at the visibility check.',media:'Separate offscreen test build with the compact player enabled, 30 seconds of warm-up and 90 seconds sampled every five seconds. This is a shorter check, not a ten-minute result.',stress:'Offscreen test process with synthetic media. Samples at the baseline and every 100 cycles, with one additional reading after settling.'}[mode];
$('cpu').textContent=mode==='stress'?'':('Average machine CPU use '+avg(num(rows,'MachineCPU')).toFixed(4)+'%. The target is below 0.5%.');
$('summary').innerHTML=Array.from($('metric').options).map(o=>{let z=num(rows,o.value);return '<tr><td>'+o.text+'</td>'+[z[0],Math.min(...z),Math.max(...z),z.at(-1)].map(v=>'<td>'+Number(fmt(v))+'</td>').join('')+'</tr>'}).join('');
}
$('a').onclick=()=>show('idle');$('b').onclick=()=>show('media');$('c').onclick=()=>show('stress');$('metric').onchange=()=>show(mode);show(mode);
</script></body></html>
'@
$html.Replace('DATA_HERE',$json)|Set-Content $To -Encoding utf8
