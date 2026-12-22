import assert from 'node:assert/strict';
import {raid} from './raid.mjs';
import {breach} from './breach.mjs';
import {repair} from './fetch.mjs';
for(const [f,u,c]of [[raid,438301,{}],[breach,438501,{move:'throw',stop:-5}],[repair,438401,{noS:false,quiet:true,seconds:10}]]){
  for(let i=0;i<2;i++)assert.deepEqual(f(u+i,c),f(u+i,{...c,charge:true,pieces:0}));
}
for(const T of [.3,1,2.5,6,10]){
  const H=8;
  const integral=Array.from({length:3},(_,j)=>Math.exp(-j*T/3/H)-Math.exp(-(j+1)*T/3/H)).reduce((a,b)=>a+b,0);
  assert(Math.abs(integral+Math.exp(-T/H)-1)<1e-12);
}
console.log('Six paired records identical at zero transit samples. Discount mass is one.');
