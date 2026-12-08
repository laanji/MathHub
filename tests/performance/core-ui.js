import {browser} from 'k6/browser';
import http from 'k6/http';
import {check} from 'k6';
import {Counter} from 'k6/metrics';
const completed=new Counter('ui_completed');
const f=JSON.parse(open(__ENV.FIXTURES));
if(f.baseUrl!=='https://localhost:5091')throw Error('Isolated Lab6 only');
export const options={scenarios:{ui:{executor:'shared-iterations',vus:1,iterations:1,maxDuration:'3m',options:{browser:{type:'chromium'}}}},thresholds:{checks:['rate==1'],ui_completed:['count==3']}};
function assert(name,value){if(!check(value,{[name]:x=>!!x}))throw Error(name);}
async function context(user,viewport){
 const res=http.post(f.baseUrl+'/api/auth/login',JSON.stringify({email:user.email,password:user.password}),{headers:{'Content-Type':'application/json',Origin:f.baseUrl}});
 if(res.status!==200)throw Error('Fixture login '+res.status);
 const c=await browser.newContext({viewport});
 await c.addCookies([{name:'mathhub.refresh',value:res.cookies['mathhub.refresh'][0].value,domain:'localhost',path:'/api/auth',secure:true,httpOnly:true,sameSite:'Strict'}]);return c;
}
async function layout(page,name){assert(name,await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));}
export default async function(){
 completed.add(0);
 const sizes=[{width:1920,height:1080},{width:1366,height:768},{width:390,height:844}];
 for(let i=0;i<sizes.length;i++){
  const viewport=sizes[i],admin=await context(f.admin,viewport);
  try{
   const page=await admin.newPage();await page.goto(f.baseUrl+'/bank',{waitUntil:'load'});
   await page.locator('input[name="topic"]').waitFor({state:'visible'});
   await page.getByLabel('Тип відповіді').selectOption('Numeric');
   assert('Numeric form has tolerance '+viewport.width,await page.locator('input[name="tolerance"]').isVisible());
   assert('Single-choice options hidden for numeric '+viewport.width,await page.locator('input[name="option0"]').count()===0);
   await page.getByLabel('Складність від 0 до 100',{exact:true}).fill('25');
   assert('Rank derived from difficulty '+viewport.width,(await page.getByLabel('Ранг',{exact:true}).inputValue())==='Базовий');
   if(i===0){
    await page.locator('input[name="topic"]').fill('Додавання');
    await page.locator('textarea[name="text"]').fill('Браузерна перевірка: 5 : 2');
    await page.locator('input[name="correctAnswer"]').fill('2.5');
    await page.locator('textarea[name="explanation"]').fill('П’ять поділити на два дорівнює 2,5.');
    await page.getByLabel('Активне завдання',{exact:true}).uncheck();
    await page.getByRole('button',{name:'Зберегти завдання',exact:true}).click();
    await page.locator('[role="status"].notice').waitFor({state:'visible'});
    assert('Numeric question saved through actual UI',(await page.locator('[role="status"].notice').textContent()).includes('Збережено'));
   }
   await layout(page,'Bank fits viewport '+viewport.width);
   if(i===0){await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:__ENV.SCREENS+'/bank.png',fullPage:false});}
   await page.goto(f.baseUrl+'/management',{waitUntil:'load'});
   await page.getByRole('button',{name:'Правила й перевірки',exact:true}).click();
   await page.locator('.cohort-row input').first().waitFor({state:'visible'});
   assert('Cohort forms visible '+viewport.width,await page.locator('.cohort-row').count()>0);
   if(i===0){await page.getByRole('button',{name:'Зберегти когорти',exact:true}).click();await page.locator('.cohort-settings [role="status"].notice').waitFor({state:'visible'});assert('Cohort save through UI',true);}
   await layout(page,'Cohort forms fit viewport '+viewport.width);
   if(i===0){await page.evaluate(()=>window.scrollTo(0,0));await page.screenshot({path:__ENV.SCREENS+'/cohorts.png',fullPage:false});}
   await page.close();
  }finally{await admin.close();}
  const user=f.students[i],student=await context(user,viewport);
  try{
   const page=await student.newPage();await page.goto(f.baseUrl+'/account',{waitUntil:'load'});
   await page.locator('.numeric-answer input').waitFor({state:'visible'});
   assert('Numeric answer accessible input '+viewport.width,await page.locator('.numeric-answer input').getAttribute('inputmode')==='decimal');
   await layout(page,'Diagnostic fits viewport '+viewport.width);
   if(i===0)await page.screenshot({path:__ENV.SCREENS+'/numeric.png',fullPage:false});
   await page.locator('.numeric-answer input').fill(user.answer.replace('.',','));
   await page.getByRole('button',{name:'Підтвердити відповідь →',exact:true}).click();
   await page.waitForFunction(n=>document.querySelector('.question-meta')?.textContent?.includes('Завдання '+(n+2)),{},user.version);
   await page.reload({waitUntil:'load'});
   await page.waitForFunction(n=>document.querySelector('.question-meta')?.textContent?.includes('Завдання '+(n+2)),{},user.version);
   assert('Numeric answer persists after reload '+viewport.width,true);
   if(i===2)await page.screenshot({path:__ENV.SCREENS+'/numeric-mobile.png',fullPage:false});
   await page.close();
  }finally{await student.close();}
  completed.add(1);
 }
}
export function handleSummary(data){return {[__ENV.RESULT]:JSON.stringify({checkedAt:new Date().toISOString(),viewports:[1920,1366,390],metrics:data.metrics},null,2)};}
