pipeline {
    agent any

    environment {
        DOTNET_CLI_TELEMETRY_OPTOUT = '1'
        APP_VERSION = "${env.BUILD_NUMBER ?: '1.0.0'}"
        API_IMAGE = "fixflow-api:${APP_VERSION}"
        WEB_IMAGE = "fixflow-web:${APP_VERSION}"
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore & Build') {
            steps {
                sh 'dotnet restore src/FixFlow.API/FixFlow.API.csproj'
                sh 'dotnet restore src/FixFlow.Web/FixFlow.Web.csproj'
                sh 'dotnet restore tests/FixFlow.Tests/FixFlow.Tests.csproj'
                sh 'dotnet build src/FixFlow.API/FixFlow.API.csproj -c Release --no-restore'
                sh 'dotnet build src/FixFlow.Web/FixFlow.Web.csproj -c Release --no-restore'
            }
        }

        stage('Automated xUnit Tests') {
            steps {
                sh 'dotnet test tests/FixFlow.Tests/FixFlow.Tests.csproj -c Release --no-restore --logger "trx;LogFileName=test_results.trx"'
            }
        }

        stage('Security & Secret Check') {
            steps {
                sh '''
                  echo "Scanning for accidental committed secrets or Supabase service keys..."
                  if grep -rnE "service_role|SUPABASE_SERVICE_ROLE_KEY|AKIA[0-9A-Z]{16}" src/ ; then
                    echo "SECURITY FAILURE: Hardcoded secret detected!"
                    exit 1
                  fi
                  echo "Security scan passed."
                '''
            }
        }

        stage('Build Docker Images') {
            steps {
                sh "docker build -t ${API_IMAGE} -t fixflow-api:latest -f Dockerfile ."
                sh "docker build -t ${WEB_IMAGE} -t fixflow-web:latest -f Dockerfile.web ."
            }
        }

        stage('Deploy Containers') {
            steps {
                sh '''
                  FIXFLOW_VERSION=${APP_VERSION} docker compose up -d --remove-orphans
                '''
            }
        }

        stage('Smoke Health Check') {
            steps {
                sh '''
                  sleep 8
                  curl -fsS http://localhost:5080/health
                '''
            }
        }
    }

    post {
        always {
            echo 'FixFlow CI/CD pipeline execution completed.'
        }
    }
}
