import {browser} from 'k6/browser';
import http from 'k6/http';
import {check} from 'k6';
import {Counter} from 'k6/metrics';
const completed=new Counter('ui_completed');
const f=JSON.parse(open(__ENV.FIXTURES));
if(f.baseUrl!=='https://localhost:5091')throw Error('Isolated Lab6 only');
export const options={scenarios:{ui:{executor:'shared-iterations',vus:1,iterations:1,maxDuration:'3m',options:{browser:{type:'chromium'}}}},thresholds:{checks:['rate==1'],ui_completed:['count==3']}};
function assert(name,value){if(!check(value,{[name]:x=>!!x}))throw Error(name);}
async function group(page){
 await page.getByLabel('Знайти групу').fill(f.groupId);
 await page.locator('.management-group > summary').first().click();
 await page.locator('select[name="teacher"]').waitFor({state:'visible'});
}
export default async function(){
 completed.add(0);
 for(const viewport of [{width:1920,height:1080},{width:1366,height:768},{width:390,height:844}]){
  const res=http.post(f.baseUrl+'/api/auth/login',JSON.stringify({email:f.admin.email,password:f.admin.password}),{headers:{'Content-Type':'application/json',Origin:f.baseUrl}});
  if(res.status!==200)throw Error('Fixture login '+res.status);
  const c=await browser.newContext({viewport});
  try{
   await c.addCookies([{name:'mathhub.refresh',value:res.cookies['mathhub.refresh'][0].value,domain:'localhost',path:'/api/auth',secure:true,httpOnly:true,sameSite:'Strict'}]);
   const page=await c.newPage();await page.goto(f.baseUrl+'/management',{waitUntil:'load'});await group(page);
   const select=page.locator('select[name="teacher"]');
   assert('Public profile selectable '+viewport.width,await select.locator('option[value="'+f.teacherId+'"]').count()===1);
   await select.selectOption('');
   assert('Empty selection cannot submit',await page.getByRole('button',{name:'Призначити викладача',exact:true}).getAttribute('disabled')!==null);
   await select.selectOption(f.teacherId);
   assert('Selection enables submit '+viewport.width,await page.getByRole('button',{name:'Призначити викладача',exact:true}).getAttribute('disabled')===null);
   assert('Profile versus account explained '+viewport.width,await page.getByRole('button',{name:'надішліть запрошення',exact:true}).isVisible());
   await page.getByRole('button',{name:'Призначити викладача',exact:true}).click();
   await page.waitForFunction(()=>document.querySelector('[role="status"].notice')?.textContent.includes('Викладача призначено.'));
   await page.reload({waitUntil:'load'});await group(page);
   assert('Assignment persists after reload '+viewport.width,await page.locator('select[name="teacher"]').inputValue()===f.teacherId);
   assert('Assignment layout fits '+viewport.width,await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
   await page.evaluate(()=>document.querySelector('.management-group').scrollIntoView({block:'start'}));
   await page.screenshot({path:__ENV.SCREENS+'/assignment-'+viewport.width+'.png',fullPage:false});
   await page.getByRole('button',{name:'надішліть запрошення',exact:true}).click();
   await page.locator('select[name="profile"]').waitFor({state:'visible'});
   assert('Invite opens with selected profile '+viewport.width,await page.locator('select[name="profile"]').inputValue()===f.teacherId);
   assert('Invite full name prefilled '+viewport.width,await page.locator('input[name="name"]').inputValue()===f.teacherName);
   assert('Invite layout fits '+viewport.width,await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
   completed.add(1);
  }finally{await c.close();}
 }
}
export function handleSummary(data){return {[__ENV.RESULT]:JSON.stringify({checkedAt:new Date().toISOString(),viewports:[1920,1366,390],metrics:data.metrics},null,2)};}
