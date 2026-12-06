import { browser } from 'k6/browser';
import { Trend, Counter } from 'k6/metrics';
import { check } from 'k6';
import exec from 'k6/execution';
import http from 'k6/http';
const fixture=JSON.parse(open(__ENV.FIXTURES));
if(fixture.baseUrl!=='https://localhost:5091') throw new Error('Only Lab6 is permitted');
const fcp=new Trend('account_fcp',true);
const usable=new Trend('account_ready',true);
const failures=new Counter('account_failures');
export const options={scenarios:{browser:{executor:'shared-iterations',vus:1,iterations:10,maxDuration:'4m',options:{browser:{type:'chromium'}}}},thresholds:{account_fcp:['max<=2000'],account_ready:['max<=2000'],account_failures:['count==0'],checks:['rate==1']},summaryTrendStats:['min','med','p(95)','max','count']};
export default async function() {
  failures.add(0);
  const login=http.post(fixture.baseUrl+'/api/auth/login',JSON.stringify({email:fixture.browser.email,password:fixture.browser.password}),{headers:{'Content-Type':'application/json',Origin:fixture.baseUrl}});
  if(login.status!==200) throw new Error('Browser fixture login failed: '+login.status);
  const cookie=login.cookies['mathhub.refresh'][0];
  const context=await browser.newContext({viewport:{width:1920,height:1080}});
  await context.addCookies([{name:'mathhub.refresh',value:cookie.value,domain:'localhost',path:'/api/auth',secure:true,httpOnly:true,sameSite:'Strict'}]);
  try {
    // A new context with a real server-issued refresh cookie and cold browser cache.
    const account=await context.newPage();
    await account.throttleNetwork({download:1250000,upload:1250000,latency:20});
    await account.goto(fixture.baseUrl+'/account',{waitUntil:'load'});
    await account.locator('main h1').waitFor({state:'visible'});
    await account.waitForFunction(()=>document.querySelector('main h1')?.textContent?.includes('Привіт'));
    const ready=await account.evaluate(()=>performance.now());
    // DOM readiness can precede the paint event. Never substitute it for a missing FCP.
    await account.waitForFunction(()=>performance.getEntriesByName('first-contentful-paint').length>0);
    const timing=await account.evaluate(()=>({fcp:performance.getEntriesByName('first-contentful-paint')[0]?.startTime,h1:document.querySelector('main h1')?.textContent,resources:performance.getEntriesByType('resource').map(r=>({name:r.name.split('/').pop(),transferSize:r.transferSize,duration:r.duration}))}));
    timing.ready=ready;
    check(timing,{'authenticated greeting rendered':t=>t.h1?.includes('Привіт'),'FCP present':t=>Number.isFinite(t.fcp)}) || failures.add(1);
    fcp.add(timing.fcp);usable.add(timing.ready);
    console.log('FCP_SAMPLE '+JSON.stringify({iteration:exec.scenario.iterationInTest,...timing}));
    if(exec.scenario.iterationInTest===0) await account.screenshot({path:__ENV.SCREENSHOT,fullPage:true});
    await account.close();
  } finally {await context.close();}
}
export function handleSummary(data) {return {[__ENV.RESULT]:JSON.stringify({checkedAt:new Date().toISOString(),network:{downloadMbps:10,uploadMbps:10,latencyMs:20},samples:10,metrics:data.metrics},null,2)};}
